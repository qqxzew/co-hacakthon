using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Hacek.Database;

/// <summary>Used only by <c>dotnet ef</c> (run with this project as startup). Migrations are generated
/// without a live database; the connection string is read from the environment when one is needed
/// (e.g. <c>dotnet ef database update</c>).</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<HacekDbContext>
{
    public HacekDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Content")
            ?? "Host=localhost;Port=5432;Database=hacek;Username=hacek";
        var builder = new DbContextOptionsBuilder<HacekDbContext>();
        HacekDbContext.Configure(builder, connectionString);
        return new HacekDbContext(builder.Options);
    }
}
