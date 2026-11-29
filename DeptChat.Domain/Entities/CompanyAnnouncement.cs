namespace DeptChat.Domain.Entities;

/// <summary>
/// The company's announcement (one per company), shown as a moving bar on the departments screen
/// while active. Admins and managers write, edit, delete and switch it on/off.
/// </summary>
public class CompanyAnnouncement
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClientId { get; set; }
    public string Text { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedByUserId { get; set; }
}
