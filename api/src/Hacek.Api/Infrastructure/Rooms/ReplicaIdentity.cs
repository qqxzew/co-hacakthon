// Owner: rooms-hub (multi-replica).

using System.Security.Cryptography;

namespace Hacek.Api.Infrastructure.Rooms;

/// <summary>This process's replica id: the value of every room lease it holds and the name of its bus channel.
/// k8s: env POD_NAME (fieldRef metadata.name). Elsewhere: machine name + a random suffix, so two processes on one
/// machine (or a restarted container) never share an id. Not personal data; safe to log.</summary>
public sealed class ReplicaIdentity
{
    public const string PodNameVariable = "POD_NAME";

    public ReplicaIdentity()
        : this(Environment.GetEnvironmentVariable(PodNameVariable))
    {
    }

    public ReplicaIdentity(string? podName)
    {
        Id = string.IsNullOrWhiteSpace(podName)
            ? $"{Environment.MachineName}-{Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(4))}"
            : podName.Trim();
    }

    public string Id { get; }

    public override string ToString() => Id;
}
