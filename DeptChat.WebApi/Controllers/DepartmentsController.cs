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

[Authorize]
[ApiController]
[Route("api/departments")]
public class DepartmentsController : ControllerBase
{
    private readonly ApplicationDbContext _dbContext;
    private readonly IHubContext<ChatHub> _hubContext;

    public DepartmentsController(ApplicationDbContext dbContext, IHubContext<ChatHub> hubContext)
    {
        _dbContext = dbContext;
        _hubContext = hubContext;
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

    /// <summary>
    /// Gets all relevant departments for the authenticated user's client workspace.
    /// - Normal Users: sees all active departments in their client and unread replies in their private room.
    /// - Managers: sees departments in their client (or assigned departments if restricted) and unread counts.
    /// - Admins: sees all departments in their client and global unread totals.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetDepartments()
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userIdClaim == null || !Guid.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized();
        }

        var roleClaim = User.FindFirstValue(ClaimTypes.Role);
        Enum.TryParse<UserRole>(roleClaim, out var role);

        var clientId = GetClientId();

        var query = _dbContext.Departments.Where(d => d.ClientId == clientId && d.IsActive);

        // By default, departments are visible to every user and manager in this client.
        // If a department has explicit managers assigned, only assigned managers see it.
        if (role == UserRole.Manager)
        {
            var assignedDeptIds = await _dbContext.DepartmentManagers
                .Where(dm => dm.UserId == userId)
                .Select(dm => dm.DepartmentId)
                .ToListAsync();

            var restrictedDeptIds = await _dbContext.DepartmentManagers
                .Where(dm => dm.Department.ClientId == clientId)
                .Select(dm => dm.DepartmentId)
                .Distinct()
                .ToListAsync();

            query = query.Where(d => assignedDeptIds.Contains(d.Id) || !restrictedDeptIds.Contains(d.Id));
        }

        var departments = await query.ToListAsync();
        var deptIds = departments.Select(d => d.Id).ToList();

        // Query latest message per department for message glimpse & sender name
        var latestMessagesQuery = _dbContext.Messages
            .Include(m => m.Sender)
            .Where(m => deptIds.Contains(m.Conversation.DepartmentId) 
                        && m.Conversation.ClientId == clientId 
                        && !m.IsDeleted
                        // Cleared messages are never previewed: cleared for everyone, or (users) by themselves.
                        && m.SequenceNumber > m.Conversation.ClearedUpToSequence && (m.ExpiresAt == null || m.ExpiresAt > DateTime.UtcNow));

        if (role == UserRole.User)
        {
            latestMessagesQuery = latestMessagesQuery.Where(m => m.Conversation.CreatedByUserId == userId
                && !_dbContext.ConversationUserClears.Any(c => c.ConversationId == m.ConversationId && c.UserId == userId && c.ClearedUpToSequence >= m.SequenceNumber));
        }
        else
        {
            // Staff: chats they cleared only for themselves.
            latestMessagesQuery = latestMessagesQuery.Where(m => !_dbContext.ConversationUserClears.Any(c => c.ConversationId == m.ConversationId && c.UserId == userId && c.ClearedUpToSequence >= m.SequenceNumber));
        }

        var latestMessagesList = await latestMessagesQuery
            .GroupBy(m => m.Conversation.DepartmentId)
            .Select(g => g.OrderByDescending(m => m.SentAt).Select(m => new
            {
                DepartmentId = g.Key,
                SenderId = m.SenderId,
                SenderName = m.Sender != null ? m.Sender.FullName : "User",
                Content = m.Content,
                SentAt = m.SentAt
            }).FirstOrDefault())
            .ToListAsync();

        var latestMessagesDict = latestMessagesList
            .Where(x => x != null)
            .ToDictionary(x => x!.DepartmentId, x => x!);

        Dictionary<Guid, int> unreadCounts;
        if (role == UserRole.User)
        {
            unreadCounts = await _dbContext.Messages
                .Where(m => deptIds.Contains(m.Conversation.DepartmentId) 
                            && m.Conversation.ClientId == clientId
                            && m.Conversation.CreatedByUserId == userId 
                            && m.SenderId != userId 
                            && m.Status < MessageDeliveryStatus.Read
                            && m.SequenceNumber > m.Conversation.ClearedUpToSequence && (m.ExpiresAt == null || m.ExpiresAt > DateTime.UtcNow)
                            && !_dbContext.ConversationUserClears.Any(c => c.ConversationId == m.ConversationId && c.UserId == userId && c.ClearedUpToSequence >= m.SequenceNumber))
                .GroupBy(m => m.Conversation.DepartmentId)
                .Select(g => new { DepartmentId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.DepartmentId, x => x.Count);
        }
        else
        {
            unreadCounts = await _dbContext.Messages
                .Where(m => deptIds.Contains(m.Conversation.DepartmentId) 
                            && m.Conversation.ClientId == clientId
                            && m.SenderRole == UserRole.User 
                            && m.Status < MessageDeliveryStatus.Read
                            && m.SequenceNumber > m.Conversation.ClearedUpToSequence && (m.ExpiresAt == null || m.ExpiresAt > DateTime.UtcNow)
                            && !_dbContext.ConversationUserClears.Any(c => c.ConversationId == m.ConversationId && c.UserId == userId && c.ClearedUpToSequence >= m.SequenceNumber))
                .GroupBy(m => m.Conversation.DepartmentId)
                .Select(g => new { DepartmentId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.DepartmentId, x => x.Count);
        }

        var result = departments.Select(dept =>
        {
            latestMessagesDict.TryGetValue(dept.Id, out var lm);
            string? senderName = null;
            string? preview = null;
            DateTime? lastAt = null;

            if (lm != null)
            {
                senderName = lm.SenderId == userId ? "You" : lm.SenderName;
                preview = SanitizePreview(lm.Content);
                lastAt = lm.SentAt;
            }

            return new DepartmentDto(
                dept.Id,
                dept.Name,
                dept.Description,
                dept.IsActive,
                unreadCounts.GetValueOrDefault(dept.Id, 0),
                senderName,
                preview,
                lastAt
            );
        })
        // Latest message first, like a chat list; departments without messages stay in their order at the end.
        .OrderByDescending(d => d.LastMessageAt ?? DateTime.MinValue)
        .ToList();

        return Ok(result);
    }

    /// <summary>
    /// Admin only: Add a new department for the current client.
    /// </summary>
    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<IActionResult> CreateDepartment([FromBody] CreateDepartmentDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
        {
            return BadRequest(new { message = "Department name is required." });
        }

        var clientId = GetClientId();

        var dept = new Department
        {
            Id = Guid.NewGuid(),
            ClientId = clientId,
            Name = dto.Name.Trim(),
            Description = dto.Description?.Trim() ?? string.Empty,
            IsActive = true
        };

        _dbContext.Departments.Add(dept);
        await _dbContext.SaveChangesAsync();

        var responseDto = new DepartmentDto(dept.Id, dept.Name, dept.Description, dept.IsActive, 0);

        // Real-time broadcast to client group
        await _hubContext.Clients.Group($"Client_{clientId}").SendAsync("DepartmentAdded", responseDto);

        return StatusCode(StatusCodes.Status201Created, responseDto);
    }

    /// <summary>
    /// Admin only: Assign a manager to a department.
    /// </summary>
    [Authorize(Roles = "Admin")]
    [HttpPost("{id}/managers")]
    public async Task<IActionResult> AssignManager(Guid id, [FromBody] AssignManagerDto dto)
    {
        var clientId = GetClientId();
        var deptExists = await _dbContext.Departments.AnyAsync(d => d.Id == id && d.ClientId == clientId);
        if (!deptExists) return NotFound(new { message = "Department not found." });

        var manager = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == dto.UserId && u.ClientId == clientId && u.Role == UserRole.Manager);
        if (manager == null) return BadRequest(new { message = "User is not a valid Manager in this organization." });

        var alreadyAssigned = await _dbContext.DepartmentManagers.AnyAsync(dm => dm.DepartmentId == id && dm.UserId == dto.UserId);
        if (alreadyAssigned) return Ok(new { message = "Manager already assigned to this department." });

        _dbContext.DepartmentManagers.Add(new DepartmentManager
        {
            DepartmentId = id,
            UserId = dto.UserId
        });
        await _dbContext.SaveChangesAsync();
        return Ok(new { message = "Manager assigned successfully." });
    }

    /// <summary>
    /// Admin only: Soft-deletes a department.
    /// </summary>
    [Authorize(Roles = "Admin")]
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteDepartment(Guid id)
    {
        var clientId = GetClientId();
        var dept = await _dbContext.Departments.FirstOrDefaultAsync(d => d.Id == id && d.ClientId == clientId);
        if (dept == null)
        {
            return NotFound(new { message = "Department not found." });
        }

        dept.IsActive = false;
        await _dbContext.SaveChangesAsync();

        // Broadcast real-time deletion to client group
        await _hubContext.Clients.Group($"Client_{clientId}").SendAsync("DepartmentDeleted", id);

        return Ok(new { message = "Department deleted successfully.", departmentId = id });
    }

    private static string SanitizePreview(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "No messages yet";
        if (raw.StartsWith("[voice:", StringComparison.OrdinalIgnoreCase)) return "🎙️ Voice message";
        if (raw.StartsWith("[image:", StringComparison.OrdinalIgnoreCase)) return "📷 Photo";
        if (raw.StartsWith("[file:", StringComparison.OrdinalIgnoreCase))
        {
            var inner = raw.Trim('[', ']');
            var parts = inner.Split(':');
            return (parts.Length >= 3 && !string.IsNullOrWhiteSpace(parts[2])) ? $"📄 {parts[2]}" : "📄 Document";
        }
        return raw.Length > 60 ? raw.Substring(0, 57) + "..." : raw;
    }
}