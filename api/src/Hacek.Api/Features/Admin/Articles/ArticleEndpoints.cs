using Hacek.Api.Features.Articles;
using Hacek.Api.Infrastructure.Admin;
using Hacek.Api.Infrastructure.Endpoints;
using Hacek.Api.Infrastructure.Time;
using Hacek.Database;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hacek.Api.Features.Admin.Articles;

/// <summary>GET /api/admin/articles?approved</summary>
public sealed class ListArticles : IEndpoint
{
    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapAdminGroup().MapGet("/articles", Handle);

    internal static async Task<IResult> Handle([FromServices] HacekDbContext db, bool? approved, CancellationToken ct)
    {
        var query = db.Articles.AsNoTracking();
        if (approved is { } a)
            query = query.Where(x => x.Approved == a);
        var rows = await query.OrderBy(x => x.Slug).ToListAsync(ct);
        return TypedResults.Ok(rows.Select(AdminMapping.ToRecord).ToList());
    }
}

/// <summary>GET /api/admin/articles/{slug}</summary>
public sealed class GetArticle : IEndpoint
{
    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapAdminGroup().MapGet("/articles/{slug}", Handle);

    internal static async Task<IResult> Handle([FromServices] HacekDbContext db, string slug, CancellationToken ct)
    {
        var row = await db.Articles.AsNoTracking().FirstOrDefaultAsync(x => x.Slug == slug, ct);
        return row is null ? AdminResults.NotFound() : TypedResults.Ok(AdminMapping.ToRecord(row));
    }
}

/// <summary>POST /api/admin/articles → 201, starts unapproved.</summary>
public sealed class CreateArticle : IEndpoint
{
    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapAdminGroup().MapPost("/articles", Handle);

    internal static async Task<IResult> Handle(
        ArticleInput body, [FromServices] HacekDbContext db, [FromServices] ContentValidator validator, [FromServices] IClock clock, [FromServices] IContentChanged changed, CancellationToken ct)
    {
        var errors = await validator.ValidateAsync(body, ct);
        if (!errors.IsValid)
            return errors.ToProblem();
        if (await db.Articles.AnyAsync(x => x.Slug == body.Slug, ct))
            return AdminResults.Duplicate("slug");

        var entity = AdminMapping.NewArticle(body, clock.UtcNow);
        db.Articles.Add(entity);
        if (!await AdminResults.TryInsertAsync(db, ct))
            return AdminResults.Duplicate("slug");
        changed.Notify();
        return TypedResults.Created($"/api/admin/articles/{Uri.EscapeDataString(entity.Slug)}", AdminMapping.ToRecord(entity));
    }
}

/// <summary>PUT /api/admin/articles/{slug}: body.slug must equal the path slug; any edit unapproves.</summary>
public sealed class UpdateArticle : IEndpoint
{
    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapAdminGroup().MapPut("/articles/{slug}", Handle);

    internal static async Task<IResult> Handle(
        string slug, ArticleInput body, [FromServices] HacekDbContext db, [FromServices] ContentValidator validator, [FromServices] IClock clock, [FromServices] IContentChanged changed, CancellationToken ct)
    {
        if (body.Slug != slug)
            return AdminResults.PathMismatch("slug");
        var errors = await validator.ValidateAsync(body, ct);
        if (!errors.IsValid)
            return errors.ToProblem();

        var entity = await db.Articles.FirstOrDefaultAsync(x => x.Slug == slug, ct);
        if (entity is null)
            return AdminResults.NotFound();
        AdminMapping.Apply(entity, body, clock.UtcNow);
        await db.SaveChangesAsync(ct);
        changed.Notify();
        return TypedResults.Ok(AdminMapping.ToRecord(entity));
    }
}

/// <summary>POST /api/admin/articles/{slug}/approve</summary>
public sealed class ApproveArticle : IEndpoint
{
    public static void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapAdminGroup().MapPost("/articles/{slug}/approve", Handle);

    internal static async Task<IResult> Handle(
        string slug, Approval body, [FromServices] HacekDbContext db, [FromServices] IClock clock, [FromServices] IContentChanged changed, CancellationToken ct)
    {
        var entity = await db.Articles.FirstOrDefaultAsync(x => x.Slug == slug, ct);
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
