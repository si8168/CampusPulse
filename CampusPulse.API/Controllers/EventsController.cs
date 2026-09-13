using CampusPulse.API.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusPulse.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class EventsController : ControllerBase
{
    private readonly CampusPulseDbContext _db;

    public EventsController(CampusPulseDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<List<Event>>> GetEvents()
    {
        return await _db.Events.OrderBy(e => e.EventDate).ToListAsync();
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<Event>> GetEvent(int id)
    {
        var evt = await _db.Events.FindAsync(id);
        if (evt == null) return NotFound();
        return Ok(evt);
    }

    [HttpPost]
    public async Task<ActionResult<Event>> CreateEvent([FromBody] Event evt)
    {
        evt.CreatedDate = DateTime.UtcNow;
        _db.Events.Add(evt);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetEvent), new { id = evt.EventId }, evt);
    }

    [HttpGet("{id}/attendance")]
    public async Task<ActionResult<int>> GetAttendance(int id)
    {
        return await _db.EventRegistrations.CountAsync(r => r.EventId == id);
    }

    [HttpPost("{id}/join")]
    public async Task<IActionResult> JoinEvent(int id, [FromQuery] int userId)
    {
        var exists = await _db.EventRegistrations.AnyAsync(r => r.EventId == id && r.UserId == userId);
        if (exists) return BadRequest("Already registered.");

        _db.EventRegistrations.Add(new EventRegistration
        {
            EventId = id,
            UserId = userId,
            RegistrationDate = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return Ok();
    }

    [HttpDelete("{id}/leave")]
    public async Task<IActionResult> LeaveEvent(int id, [FromQuery] int userId)
    {
        var reg = await _db.EventRegistrations.FirstOrDefaultAsync(r => r.EventId == id && r.UserId == userId);
        if (reg == null) return NotFound();

        _db.EventRegistrations.Remove(reg);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpGet("{id}/registered")]
    public async Task<ActionResult<bool>> IsRegistered(int id, [FromQuery] int userId)
    {
        return await _db.EventRegistrations.AnyAsync(r => r.EventId == id && r.UserId == userId);
    }

    [HttpGet("{id}/registrations")]
    public async Task<ActionResult<List<EventRegistration>>> GetRegistrations(int id)
    {
        return await _db.EventRegistrations.Where(r => r.EventId == id).ToListAsync();
    }
}