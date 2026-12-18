namespace DoctorX.API.Configuration;

public sealed class JwtSettings
{
    public string Issuer { get; set; } = "DoctorX.API";
    public string Audience { get; set; } = "DoctorX.Desktop";
    public string SigningKey { get; set; } = string.Empty;
    public int AccessTokenMinutes { get; set; } = 60;
}

public sealed class ExternalServicesSettings
{
    public string AiServiceBaseUrl { get; set; } = "http://127.0.0.1:8001";
    public string AiServiceInternalToken { get; set; } = string.Empty;
    public string GoogleMapsApiKey { get; set; } = string.Empty;
    public string GoogleSearchApiKey { get; set; } = string.Empty;
    public string GoogleSearchCx { get; set; } = string.Empty;
    public string DocumentStorageDirectory { get; set; } = "storage/documents";
}
