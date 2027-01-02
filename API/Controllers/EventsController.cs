using Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Persistence;

namespace API.Controllers;

// The EventsController class inherits from BaseApiController and takes an AppDbContext as a constructor parameter. This allows the controller to access the database context for performing CRUD operations on events.
public class EventsController(AppDbContext context) : BaseApiController
{
    [HttpGet]
    public async Task<ActionResult<List<Event>>> GetEvent(string? category = null)
    {
        var query = context.Events.AsQueryable();

        if (!string.IsNullOrEmpty(category))
        {
            var wanted = category.ToLowerInvariant();
            query = query.Where(e => e.Category != null && e.Category.ToLower() == wanted);
        }

        return await query.OrderBy(e => e.Date).ThenBy(e => e.Id).ToListAsync();
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<Event>> GetEventDetail(string id)
    {
        var evt = await context.Events.FindAsync(id);
        
        if(evt == null) return NotFound();
        
        return evt;
    }
} 
        