namespace Unwalked.Infrastructure.Security;

public sealed class GoogleOptions
{
    public const string SectionName = "Google";
    public const string MetadataAddress = "https://accounts.google.com/.well-known/openid-configuration";

    public string ClientId { get; set; } = string.Empty;
}
