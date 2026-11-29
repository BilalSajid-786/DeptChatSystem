namespace DeptChat.Shared.DTOs;

/// <summary>One information line of the company (bullet on the departments screen).</summary>
public record InfoItemDto(Guid Id, string Text, bool IsActive, DateTime CreatedAt, DateTime? UpdatedAt = null);

/// <summary>The company's announcement (moving bar on the departments screen).</summary>
public record AnnouncementDto(string Text, bool IsActive, DateTime? UpdatedAt = null);

/// <summary>
/// Information for the departments screen. For everyone (GET api/info): only active lines, newest first,
/// and the announcement only when it is on. For staff (GET api/info/manage): every line and the announcement in any state.
/// </summary>
public record CompanyInfoDto(List<InfoItemDto> Items, AnnouncementDto? Announcement = null);

/// <summary>Add or edit an information line (admins and managers).</summary>
public record SaveInfoItemDto(string Text, bool IsActive = true);

/// <summary>Write or edit the announcement (admins and managers).</summary>
public record SaveAnnouncementDto(string Text, bool IsActive = true);
