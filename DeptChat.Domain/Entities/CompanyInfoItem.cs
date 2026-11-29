namespace DeptChat.Domain.Entities;

/// <summary>
/// One line of information for the users of a company (shown as a bullet on the departments screen
/// while active). Admins and managers add, edit, delete and switch lines on/off.
/// </summary>
public class CompanyInfoItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClientId { get; set; }
    public string Text { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedByUserId { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
