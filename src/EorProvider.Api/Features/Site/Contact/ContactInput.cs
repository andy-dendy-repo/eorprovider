using System.ComponentModel.DataAnnotations;
using EorProvider.Api.Infrastructure.Database;

namespace EorProvider.Api.Features.Site.Contact;

/// <summary>
/// The contact form fields (<c>Input.*</c>). All nullable: the page trims the values (<see cref="Trim"/>) and then validates
/// them. <see cref="Topic"/> is a <see cref="ContactTopics"/> slug and <see cref="Provider"/> a visible provider's slug; the
/// page checks both against its lists.
/// </summary>
public sealed class ContactInput
{
    public const int MessageMinLength = 10;

    /// <summary>No whitespace or <c>?&amp;,;&lt;&gt;"</c>: the address goes into a <c>mailto:</c> link in the admin.</summary>
    public const string EmailPattern = @"^[^\s?&,;<>""]+$";

    [Required(ErrorMessage = "Enter your name.")]
    [StringLength(FieldLengths.Name, ErrorMessage = "Use at most {1} characters.")]
    public string? Name { get; set; }

    [Required(ErrorMessage = "Enter your email address.")]
    [StringLength(FieldLengths.Email, ErrorMessage = "Use at most {1} characters.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address, e.g. name@company.com.")]
    [RegularExpression(EmailPattern, ErrorMessage = "Enter a valid email address, e.g. name@company.com.")]
    public string? Email { get; set; }

    [StringLength(FieldLengths.Company, ErrorMessage = "Use at most {1} characters.")]
    public string? Company { get; set; }

    [Required(ErrorMessage = "Choose a topic.")]
    public string? Topic { get; set; }

    [StringLength(FieldLengths.Slug, ErrorMessage = "Choose a provider from the list.")]
    public string? Provider { get; set; }

    [Required(ErrorMessage = "Enter your message.")]
    [StringLength(FieldLengths.ContactMessage, MinimumLength = MessageMinLength, ErrorMessage = "Write between {2} and {1} characters.")]
    public string? Message { get; set; }

    /// <summary>Trims every value; blank values become null.</summary>
    public void Trim()
    {
        Name = Clean(Name);
        Email = Clean(Email);
        Company = Clean(Company);
        Topic = Clean(Topic);
        Provider = Clean(Provider);
        Message = Clean(Message);
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
