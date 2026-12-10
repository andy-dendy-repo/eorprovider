namespace EorProvider.Api.Domain;

/// <summary>A message sent through the public contact form; read and deleted in the admin.</summary>
public sealed class ContactMessage
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Email { get; set; }
    public string? Company { get; set; }
    public ContactTopic Topic { get; set; }
    public required string Message { get; set; }
    /// <summary>The provider the message is about (e.g. a data correction); null when none or when it was deleted.</summary>
    public int? ProviderId { get; set; }
    public Provider? Provider { get; set; }
    /// <summary>When the message was received, UTC.</summary>
    public DateTime CreatedAt { get; set; }
}
