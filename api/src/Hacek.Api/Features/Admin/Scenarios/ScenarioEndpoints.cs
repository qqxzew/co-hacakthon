using Hacek.Api.Infrastructure.Admin;
using Hacek.Api.Infrastructure.Endpoints;
using Hacek.Api.Infrastructure.Time;
using Hacek.Database;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hacek.Api.Features.Admin.Scenarios;

/// <summary>GET /api/admin/scenarios?approved&amp;world</summary>
public sealed class ListScenarios : IEndpoint
{
    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapAdminGroup().MapGet("/scenarios", Handle);

    internal static async Task<IResult> Handle([FromServices] HacekDbContext db, bool? approved, string? world, CancellationToken ct)
    {
        var query = db.Scenarios.AsNoTracking();
        if (approved is { } a)
            query = query.Where(s => s.Approved == a);
        if (world is not null)
        {
            if (!AdminMapping.TryParseQuery<World>(world, out var w))
                return AdminResults.BadQuery("world");
            var wire = AdminMapping.Wire(w);
            query = query.Where(s => s.World == wire);
        }
        var rows = await query.OrderBy(s => s.Id).ToListAsync(ct);
        return TypedResults.Ok(rows.Select(AdminMapping.ToRecord).ToList());
    }
}

/// <summary>GET /api/admin/scenarios/{id}</summary>
public sealed class GetScenario : IEndpoint
{
    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapAdminGroup().MapGet("/scenarios/{id}", Handle);

    internal static async Task<IResult> Handle([FromServices] HacekDbContext db, string id, CancellationToken ct)
    {
        var row = await db.Scenarios.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct);
        return row is null ? AdminResults.NotFound() : TypedResults.Ok(AdminMapping.ToRecord(row));
    }
}

/// <summary>POST /api/admin/scenarios → 201, starts unapproved.</summary>
public sealed class CreateScenario : IEndpoint
{
    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapAdminGroup().MapPost("/scenarios", Handle);

    internal static async Task<IResult> Handle(
        ScenarioInput body, [FromServices] HacekDbContext db, [FromServices] ContentValidator validator, [FromServices] IClock clock, [FromServices] IContentChanged changed, CancellationToken ct)
    {
        var errors = await validator.ValidateAsync(body, ct);
        if (!errors.IsValid)
            return errors.ToProblem();
        if (await db.Scenarios.AnyAsync(s => s.Id == body.Id, ct))
            return AdminResults.Duplicate("id");

        var entity = AdminMapping.NewScenario(body, clock.UtcNow);
        db.Scenarios.Add(entity);
        if (!await AdminResults.TryInsertAsync(db, ct))
            return AdminResults.Duplicate("id");
        changed.Notify();
        return TypedResults.Created($"/api/admin/scenarios/{Uri.EscapeDataString(entity.Id)}", AdminMapping.ToRecord(entity));
    }
}

/// <summary>PUT /api/admin/scenarios/{id}: body.id must equal the path id; any edit unapproves.</summary>
public sealed class UpdateScenario : IEndpoint
{
    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapAdminGroup().MapPut("/scenarios/{id}", Handle);

    internal static async Task<IResult> Handle(
        string id, ScenarioInput body, [FromServices] HacekDbContext db, [FromServices] ContentValidator validator, [FromServices] IClock clock, [FromServices] IContentChanged changed, CancellationToken ct)
    {
        if (body.Id != id)
            return AdminResults.PathMismatch("id");
        var errors = await validator.ValidateAsync(body, ct);
        if (!errors.IsValid)
            return errors.ToProblem();

        var entity = await db.Scenarios.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (entity is null)
            return AdminResults.NotFound();
        AdminMapping.Apply(entity, body, clock.UtcNow);
        await db.SaveChangesAsync(ct);
        changed.Notify();
        return TypedResults.Ok(AdminMapping.ToRecord(entity));
    }
}

/// <summary>POST /api/admin/scenarios/{id}/approve: publish to (or withdraw from) game and portal.</summary>
public sealed class ApproveScenario : IEndpoint
{
    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapAdminGroup().MapPost("/scenarios/{id}/approve", Handle);

    internal static async Task<IResult> Handle(
        string id, Approval body, [FromServices] HacekDbContext db, [FromServices] IClock clock, [FromServices] IContentChanged changed, CancellationToken ct)
    {
        var entity = await db.Scenarios.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (entity is null)
            return AdminResults.NotFound();
        if (entity.Approved != body.Approved)
        {
            entity.Approved = body.Approved;
            await db.SaveChangesAsync(ct);
        }
        changed.Notify();
        return TypedResults.Ok(AdminMapping.ToRecord(entity));
    }
}
