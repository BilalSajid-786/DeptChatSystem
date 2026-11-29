using System.Security.Claims;
using DeptChat.Domain.Entities;
using DeptChat.Infrastructure.Persistence;
using DeptChat.Shared.DTOs;
using DeptChat.Shared.Enums;
using DeptChat.WebApi.Hubs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace DeptChat.WebApi.Controllers;

/// <summary>
/// Information lines (bullets) and the announcement (moving bar) on the departments screen.
/// Everyone reads the active ones of their own company; admins and managers manage them for the whole company.
/// Every change is pushed live to the company ("CompanyInfoChanged") so open apps and web pages reload it.
/// </summary>
[Authorize]
[ApiController]
[Route("api/info")]
public class InfoController : ControllerBase
{
    private const int MaxItemLength = 500;
    private const int MaxAnnouncementLength = 300;

    private readonly ApplicationDbContext _dbContext;
    private readonly IHubContext<ChatHub> _hubContext;

    public InfoController(ApplicationDbContext dbContext, IHubContext<ChatHub> hubContext)
    {
        _dbContext = dbContext;
        _hubContext = hubContext;
    }

    /// <summary>Everyone: active lines (newest first) and the announcement when it is on.</summary>
    [HttpGet]
    public async Task<IActionResult> GetActive()
    {
        var clientId = GetClientId();
        var items = await _dbContext.CompanyInfoItems.AsNoTracking()
            .Where(i => i.ClientId == clientId && i.IsActive)
            .OrderByDescending(i => i.CreatedAt)
            .Select(i => new InfoItemDto(i.Id, i.Text, i.IsActive, i.CreatedAt, i.UpdatedAt))
            .ToListAsync();
        var announcement = await _dbContext.CompanyAnnouncements.AsNoTracking()
            .Where(a => a.ClientId == clientId && a.IsActive)
            .Select(a => new AnnouncementDto(a.Text, a.IsActive, a.UpdatedAt))
            .FirstOrDefaultAsync();
        return Ok(new CompanyInfoDto(items, announcement));
    }

    /// <summary>Admins and managers: every line (newest first) and the announcement in any state.</summary>
    [HttpGet("manage")]
    public async Task<IActionResult> GetAll()
    {
        if (!IsStaff()) return Forbid();
        var clientId = GetClientId();
        var items = await _dbContext.CompanyInfoItems.AsNoTracking()
            .Where(i => i.ClientId == clientId)
            .OrderByDescending(i => i.CreatedAt)
            .Select(i => new InfoItemDto(i.Id, i.Text, i.IsActive, i.CreatedAt, i.UpdatedAt))
            .ToListAsync();
        var announcement = await _dbContext.CompanyAnnouncements.AsNoTracking()
            .Where(a => a.ClientId == clientId)
            .Select(a => new AnnouncementDto(a.Text, a.IsActive, a.UpdatedAt))
            .FirstOrDefaultAsync();
        return Ok(new CompanyInfoDto(items, announcement));
    }

    [HttpPost("items")]
    public async Task<IActionResult> AddItem([FromBody] SaveInfoItemDto dto)
    {
        if (!IsStaff()) return Forbid();
        var text = dto?.Text?.Trim() ?? string.Empty;
        if (text.Length == 0) return BadRequest(new { message = "Please type the information." });
        if (text.Length > MaxItemLength) return BadRequest(new { message = $"Information can be at most {MaxItemLength} characters." });

        var item = new CompanyInfoItem
        {
            ClientId = GetClientId(),
            Text = text,
            IsActive = dto!.IsActive,
            CreatedAt = DateTime.UtcNow,
            CreatedByUserId = GetUserId()
        };
        _dbContext.CompanyInfoItems.Add(item);
        await _dbContext.SaveChangesAsync();
        await NotifyChangedAsync(item.ClientId);
        return Ok(new InfoItemDto(item.Id, item.Text, item.IsActive, item.CreatedAt, item.UpdatedAt));
    }

    [HttpPut("items/{id}")]
    public async Task<IActionResult> UpdateItem(Guid id, [FromBody] SaveInfoItemDto dto)
    {
        if (!IsStaff()) return Forbid();
        var text = dto?.Text?.Trim() ?? string.Empty;
        if (text.Length == 0) return BadRequest(new { message = "Please type the information." });
        if (text.Length > MaxItemLength) return BadRequest(new { message = $"Information can be at most {MaxItemLength} characters." });

        var clientId = GetClientId();
        var item = await _dbContext.CompanyInfoItems.FirstOrDefaultAsync(i => i.Id == id && i.ClientId == clientId);
        if (item == null) return NotFound(new { message = "Information not found." });

        item.Text = text;
        item.IsActive = dto!.IsActive;
        item.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync();
        await NotifyChangedAsync(clientId);
        return Ok(new InfoItemDto(item.Id, item.Text, item.IsActive, item.CreatedAt, item.UpdatedAt));
    }

    [HttpDelete("items/{id}")]
    public async Task<IActionResult> DeleteItem(Guid id)
    {
        if (!IsStaff()) return Forbid();
        var clientId = GetClientId();
        var item = await _dbContext.CompanyInfoItems.FirstOrDefaultAsync(i => i.Id == id && i.ClientId == clientId);
        if (item == null) return NotFound(new { message = "Information not found." });

        _dbContext.CompanyInfoItems.Remove(item);
        await _dbContext.SaveChangesAsync();
        await NotifyChangedAsync(clientId);
        return Ok(new { message = "Information deleted." });
    }

    /// <summary>Admins and managers: write or edit the announcement (one per company).</summary>
    [HttpPut("announcement")]
    public async Task<IActionResult> SaveAnnouncement([FromBody] SaveAnnouncementDto dto)
    {
        if (!IsStaff()) return Forbid();
        var text = dto?.Text?.Trim() ?? string.Empty;
        if (text.Length == 0) return BadRequest(new { message = "Please type the announcement." });
        if (text.Length > MaxAnnouncementLength) return BadRequest(new { message = $"The announcement can be at most {MaxAnnouncementLength} characters." });

        var clientId = GetClientId();
        var announcement = await _dbContext.CompanyAnnouncements.FirstOrDefaultAsync(a => a.ClientId == clientId);
        if (announcement == null)
        {
            announcement = new CompanyAnnouncement { ClientId = clientId };
            _dbContext.CompanyAnnouncements.Add(announcement);
        }
        announcement.Text = text;
        announcement.IsActive = dto!.IsActive;
        announcement.UpdatedAt = DateTime.UtcNow;
        announcement.UpdatedByUserId = GetUserId();
        await _dbContext.SaveChangesAsync();
        await NotifyChangedAsync(clientId);
        return Ok(new AnnouncementDto(announcement.Text, announcement.IsActive, announcement.UpdatedAt));
    }

    [HttpDelete("announcement")]
    public async Task<IActionResult> DeleteAnnouncement()
    {
        if (!IsStaff()) return Forbid();
        var clientId = GetClientId();
        var announcement = await _dbContext.CompanyAnnouncements.FirstOrDefaultAsync(a => a.ClientId == clientId);
        if (announcement == null) return NotFound(new { message = "There is no announcement." });

        _dbContext.CompanyAnnouncements.Remove(announcement);
        await _dbContext.SaveChangesAsync();
        await NotifyChangedAsync(clientId);
        return Ok(new { message = "Announcement deleted." });
    }

    // Every open app and web page of this company reloads the information.
    private async Task NotifyChangedAsync(Guid clientId)
    {
        try
        {
            await _hubContext.Clients.Group($"Client_{clientId}").SendAsync("CompanyInfoChanged");
        }
        catch { }
    }

    private bool IsStaff()
    {
        var role = GetUserRole();
        return role == UserRole.Admin || role == UserRole.Manager;
    }

    private Guid GetClientId()
    {
        var claim = User.FindFirstValue("client_id");
        if (claim != null && Guid.TryParse(claim, out var cid))
        {
            return cid;
        }
        return Guid.Parse("00000000-0000-0000-0000-000000000001");
    }

    private Guid GetUserId()
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(userIdClaim, out var id) ? id : Guid.Empty;
    }

    private UserRole GetUserRole()
    {
        var roleClaim = User.FindFirstValue(ClaimTypes.Role);
        return Enum.TryParse<UserRole>(roleClaim, out var role) ? role : UserRole.User;
    }
}
