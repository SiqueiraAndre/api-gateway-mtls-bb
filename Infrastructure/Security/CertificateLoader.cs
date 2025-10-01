using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace ApiGatewayBB.Infrastructure.Security;

public sealed class CertificateLoader
{
    private readonly IConfiguration _configuration;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<CertificateLoader> _logger;

    public CertificateLoader(
        IConfiguration configuration, 
        IWebHostEnvironment environment,
        ILogger<CertificateLoader> logger)
    {
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public X509Certificate2 LoadClientCertificate()
    {
        var config = _configuration.GetSection("Bb");
        var usePem = config.GetValue<bool>("UsePem");

        _logger.LogInformation("Iniciando carregamento do certificado cliente. UsePem={UsePem}", usePem);

        if (usePem && TryLoadFromPem(config, out var pemCertificate))
        {
            _logger.LogInformation("Certificado carregado via PEM com sucesso");
            return pemCertificate;
        }

        if (TryLoadFromPfx(config, out var pfxCertificate))
        {
            _logger.LogInformation("Certificado carregado via PFX com sucesso");
            return pfxCertificate;
        }

        if (TryLoadFromStore(config, out var storeCertificate))
        {
            _logger.LogInformation("Certificado carregado do Store com sucesso");
            return storeCertificate;
        }

        var errorMessage = "Não foi possível carregar o certificado de cliente. Verifique as configurações no appsettings.json.";
        _logger.LogError(errorMessage);
        throw new InvalidOperationException(errorMessage);
    }

    private bool TryLoadFromPem(IConfigurationSection config, out X509Certificate2 certificate)
    {
        certificate = null!;

        var pemCrt = config["ClientCertPemCrtPath"];
        var pemKey = config["ClientCertPemKeyPath"];
        var pemKeyPassword = config["ClientCertPemKeyPassword"];

        if (string.IsNullOrWhiteSpace(pemCrt) || string.IsNullOrWhiteSpace(pemKey))
        {
            _logger.LogDebug("Caminhos PEM não configurados ou vazios");
            return false;
        }

        try
        {
            var fullCrtPath = Path.IsPathRooted(pemCrt) ? pemCrt : Path.Combine(_environment.ContentRootPath, pemCrt);
            var fullKeyPath = Path.IsPathRooted(pemKey) ? pemKey : Path.Combine(_environment.ContentRootPath, pemKey);

            _logger.LogDebug("Carregando PEM: crt={CrtPath}, key={KeyPath}", fullCrtPath, fullKeyPath);

            var certPem = File.ReadAllText(fullCrtPath);
            var keyPem = File.ReadAllText(fullKeyPath);

            using var publicCert = X509Certificate2.CreateFromPem(certPem);
            certificate = CreateCertificateWithPrivateKey(publicCert, keyPem, pemKeyPassword);
            
            ValidateCertificate(certificate);
            return certificate?.HasPrivateKey == true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Falha ao carregar certificado PEM");
            return false;
        }
    }

    private bool TryLoadFromPfx(IConfigurationSection config, out X509Certificate2 certificate)
    {
        certificate = null!;

        var certPath = config["ClientCertPath"];
        var certPassword = config["ClientCertPassword"];

        if (string.IsNullOrEmpty(certPath))
        {
            _logger.LogDebug("Caminho PFX não configurado");
            return false;
        }

        try
        {
            var keyStorageFlags = OperatingSystem.IsMacOS()
                ? X509KeyStorageFlags.DefaultKeySet | X509KeyStorageFlags.Exportable | X509KeyStorageFlags.PersistKeySet
                : X509KeyStorageFlags.EphemeralKeySet | X509KeyStorageFlags.Exportable;

            try
            {
                certificate = new X509Certificate2(certPath, certPassword, keyStorageFlags);
                _logger.LogDebug("Certificado PFX carregado com {KeyStorageFlags}", keyStorageFlags);
            }
            catch (Exception ex) when (OperatingSystem.IsMacOS())
            {
                _logger.LogDebug(ex, "Fallback para EphemeralKeySet no macOS");
                certificate = new X509Certificate2(certPath, certPassword, 
                    X509KeyStorageFlags.EphemeralKeySet | X509KeyStorageFlags.Exportable);
            }

            ValidateCertificate(certificate);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Falha ao carregar certificado PFX em {CertPath}", certPath);
            return false;
        }
    }

    private bool TryLoadFromStore(IConfigurationSection config, out X509Certificate2 certificate)
    {
        certificate = null!;

        var thumbprint = config["ClientCertThumbprint"];
        if (string.IsNullOrEmpty(thumbprint))
        {
            _logger.LogDebug("Thumbprint não configurado");
            return false;
        }

        var storeLocation = Enum.TryParse(config["ClientCertStoreLocation"], out StoreLocation loc)
            ? loc : StoreLocation.CurrentUser;
        var storeName = Enum.TryParse(config["ClientCertStoreName"], out StoreName name)
            ? name : StoreName.My;

        try
        {
            using var store = new X509Store(storeName, storeLocation);
            store.Open(OpenFlags.ReadOnly);
            
            certificate = store.Certificates
                .Find(X509FindType.FindByThumbprint, thumbprint, validOnly: false)
                .OfType<X509Certificate2>()
                .FirstOrDefault(c => c.HasPrivateKey);

            if (certificate != null)
            {
                ValidateCertificate(certificate);
                _logger.LogDebug("Certificado encontrado no store {StoreLocation}/{StoreName}", storeLocation, storeName);
                return true;
            }

            _logger.LogWarning("Certificado com thumbprint {Thumbprint} não encontrado em {StoreLocation}/{StoreName}", thumbprint, storeLocation, storeName);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Falha ao acessar certificate store");
            return false;
        }
    }

    private X509Certificate2 CreateCertificateWithPrivateKey(
        X509Certificate2 publicCert, 
        string keyPem, 
        string? password)
    {
        if (keyPem.Contains("BEGIN RSA PRIVATE KEY") || keyPem.Contains("BEGIN PRIVATE KEY"))
        {
            using var rsa = RSA.Create();
            
            if (keyPem.Contains("BEGIN ENCRYPTED PRIVATE KEY"))
            {
                if (string.IsNullOrEmpty(password))
                    throw new InvalidOperationException("Chave PEM encriptada requer senha. Configure Bb:ClientCertPemKeyPassword");
                rsa.ImportFromEncryptedPem(keyPem, password);
            }
            else
            {
                rsa.ImportFromPem(keyPem);
            }
            
            return publicCert.CopyWithPrivateKey(rsa);
        }

        if (keyPem.Contains("BEGIN EC PRIVATE KEY"))
        {
            using var ecdsa = ECDsa.Create();
            
            if (keyPem.Contains("BEGIN ENCRYPTED PRIVATE KEY"))
            {
                if (string.IsNullOrEmpty(password))
                    throw new InvalidOperationException("Chave PEM encriptada requer senha. Configure Bb:ClientCertPemKeyPassword");
                ecdsa.ImportFromEncryptedPem(keyPem, password);
            }
            else
            {
                ecdsa.ImportFromPem(keyPem);
            }
            
            return publicCert.CopyWithPrivateKey(ecdsa);
        }

        throw new InvalidOperationException("Tipo de chave PEM não suportado");
    }

    private void ValidateCertificate(X509Certificate2 certificate)
    {
        if (!certificate.HasPrivateKey)
            throw new InvalidOperationException("Certificado sem chave privada");

        var hasClientAuth = certificate.Extensions
            .OfType<X509EnhancedKeyUsageExtension>()
            .SelectMany(e => e.EnhancedKeyUsages.Cast<Oid>())
            .Any(oid => oid?.Value == "1.3.6.1.5.5.7.3.2");

        if (!hasClientAuth)
        {
            _logger.LogWarning("Certificado não possui EKU 'Client Authentication'. O servidor pode rejeitar a conexão mTLS");
        }

        var now = DateTime.UtcNow;
        if (now < certificate.NotBefore || now > certificate.NotAfter)
        {
            _logger.LogWarning("Certificado fora da validade. NotBefore={NotBefore}, NotAfter={NotAfter}", 
                certificate.NotBefore, certificate.NotAfter);
        }

        _logger.LogDebug("Certificado validado - Subject={Subject}, Thumbprint={Thumbprint}, Valido até={NotAfter}", 
            certificate.Subject, certificate.Thumbprint, certificate.NotAfter);
    }
}