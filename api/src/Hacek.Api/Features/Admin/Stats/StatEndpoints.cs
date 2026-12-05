using Hacek.Api.Features.Stats;
using Hacek.Api.Infrastructure.Admin;
using Hacek.Api.Infrastructure.Endpoints;
using Hacek.Api.Infrastructure.Time;
using Hacek.Database;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hacek.Api.Features.Admin.Stats;

/// <summary>GET /api/admin/stats?approved</summary>
public sealed class ListStats : IEndpoint
{
    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapAdminGroup().MapGet("/stats", Handle);

    internal static async Task<IResult> Handle([FromServices] HacekDbContext db, bool? approved, CancellationToken ct)
    {
        var query = db.Stats.AsNoTracking();
        if (approved is { } a)
            query = query.Where(x => x.Approved == a);
        var rows = await query.OrderBy(x => x.Id).ToListAsync(ct);
        return TypedResults.Ok(rows.Select(AdminMapping.ToRecord).ToList());
    }
}

/// <summary>POST /api/admin/stats → 201, starts unapproved.</summary>
public sealed class CreateStat : IEndpoint
{
    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapAdminGroup().MapPost("/stats", Handle);

    internal static async Task<IResult> Handle(Stat body, [FromServices] HacekDbContext db, [FromServices] IClock clock, [FromServices] IContentChanged changed, CancellationToken ct)
    {
        var errors = ContentValidator.CheckStat(body);
        if (!errors.IsValid)
            return errors.ToProblem();
        if (await db.Stats.AnyAsync(x => x.Id == body.Id, ct))
            return AdminResults.Duplicate("id");

        var entity = AdminMapping.NewStat(body, clock.UtcNow);
        db.Stats.Add(entity);
        if (!await AdminResults.TryInsertAsync(db, ct))
            return AdminResults.Duplicate("id");
        changed.Notify();
        return TypedResults.Created($"/api/admin/stats/{Uri.EscapeDataString(entity.Id)}", AdminMapping.ToRecord(entity));
    }
}

/// <summary>PUT /api/admin/stats/{id}: body.id must equal the path id; any edit unapproves.</summary>
public sealed class UpdateStat : IEndpoint
{
    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapAdminGroup().MapPut("/stats/{id}", Handle);

    internal static async Task<IResult> Handle(
        string id, Stat body, [FromServices] HacekDbContext db, [FromServices] IClock clock, [FromServices] IContentChanged changed, CancellationToken ct)
    {
        if (body.Id != id)
            return AdminResults.PathMismatch("id");
        var errors = ContentValidator.CheckStat(body);
        if (!errors.IsValid)
            return errors.ToProblem();

        var entity = await db.Stats.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null)
            return AdminResults.NotFound();
        AdminMapping.Apply(entity, body, clock.UtcNow);
        await db.SaveChangesAsync(ct);
        changed.Notify();
        return TypedResults.Ok(AdminMapping.ToRecord(entity));
    }
}

/// <summary>POST /api/admin/stats/{id}/approve</summary>
public sealed class ApproveStat : IEndpoint
{
    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapAdminGroup().MapPost("/stats/{id}/approve", Handle);

    internal static async Task<IResult> Handle(
        string id, Approval body, [FromServices] HacekDbContext db, [FromServices] IClock clock, [FromServices] IContentChanged changed, CancellationToken ct)
    {
        var entity = await db.Stats.FirstOrDefaultAsync(x => x.Id == id, ct);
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
