using System.Text.Json;
using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Configuration;

namespace Erp.Api.Platform;

public sealed record ProposeConfigRequest(JsonElement Value, long BaseRevision, DateTimeOffset? EffectiveFrom, string Reason);
public sealed record TransitionConfigRequest(string Checksum, string Reason);
public sealed record RollbackConfigRequest(long BaseRevision, DateTimeOffset? EffectiveFrom, string Reason);
public sealed record ConfigHistoryResponse(IReadOnlyList<ConfigChange> Items, long? NextCursor);

[Capability("CFG-01")]
[Capability("CFG-02")]
[Capability("CFG-03")]
[Capability("CFG-07")]
[Capability("CFG-08")]
public static class ConfigurationEndpoints
{
    public static RouteGroupBuilder MapConfigurationEndpoints(this RouteGroupBuilder scope, string namePrefix)
    {
        var config = scope.MapGroup("/configuration").WithTags("Configuration");
        config.MapGet("/registry", async (ConfigChangeHandler handler, CancellationToken ct) =>
                TypedResults.Ok(await handler.RegistryAsync(ct).ConfigureAwait(false)))
            .WithName(namePrefix + "ConfigurationRegistry");
        config.MapGet("/", async (ConfigChangeHandler handler, CancellationToken ct) =>
                TypedResults.Ok(await handler.ListAsync(ct).ConfigureAwait(false)))
            .WithName(namePrefix + "ListConfiguration");

        config.MapGet("/{key}/revisions", async (ConfigChangeHandler handler, string key, long? beforeRevision, int? limit, CancellationToken ct) =>
            {
                var size = limit ?? 50;
                var items = await handler.HistoryAsync(key, beforeRevision, size, ct).ConfigureAwait(false);
                return TypedResults.Ok(new ConfigHistoryResponse(items, items.Count == size ? items[^1].Revision : null));
            }).WithName(namePrefix + "ConfigHistory");

        config.MapGet("/{key}/revisions/{revisionId:guid}", async (HttpContext http, ConfigChangeHandler handler, string key, Guid revisionId, CancellationToken ct) =>
            {
                var result = await handler.GetAsync(key, revisionId, ct).ConfigureAwait(false);
                http.Response.SetETag(result.Version);
                return TypedResults.Ok(result);
            }).WithName(namePrefix + "GetConfigurationRevision").WithEntityVersion();

        config.MapPost("/{key}/revisions", async (HttpContext http, ConfigChangeHandler handler, string key, ProposeConfigRequest body, CancellationToken ct) =>
            {
                var result = await handler.ProposeAsync(new ProposeConfig(key, body.Value, body.BaseRevision, body.EffectiveFrom, body.Reason), ct).ConfigureAwait(false);
                http.Response.SetETag(result.Version);
                return TypedResults.Created($"{http.Request.Path.Value!.TrimEnd('/')}/{result.Id:D}", result);
            }).WithName(namePrefix + "ProposeConfiguration").RequireIdempotency("configuration.propose").WithEntityVersion();

        foreach (var action in new[] { "approve", "publish", "cancel" })
        {
            config.MapPost("/{key}/revisions/{revisionId:guid}/" + action,
                async (HttpContext http, ConfigChangeHandler handler, string key, Guid revisionId, TransitionConfigRequest body, CancellationToken ct) =>
                {
                    var result = await handler.TransitionAsync(new ConfigTransition(key, revisionId, http.Request.RequireIfMatch(), body.Checksum, body.Reason), action, ct).ConfigureAwait(false);
                    http.Response.SetETag(result.Version);
                    return TypedResults.Ok(result);
                }).WithName(namePrefix + "Configuration" + action).RequireIdempotency("configuration." + action).WithEntityVersion(requiresIfMatch: true);
        }

        config.MapPost("/{key}/revisions/{revisionId:guid}/rollback", async (HttpContext http, ConfigChangeHandler handler, string key, Guid revisionId, RollbackConfigRequest body, CancellationToken ct) =>
            {
                var result = await handler.RollbackAsync(key, revisionId, body.BaseRevision, body.EffectiveFrom, body.Reason, ct).ConfigureAwait(false);
                http.Response.SetETag(result.Version);
                var path = http.Request.Path.Value!;
                return TypedResults.Created($"{path[..path.LastIndexOf("/revisions/", StringComparison.Ordinal)]}/revisions/{result.Id:D}", result);
            }).WithName(namePrefix + "RollbackConfiguration").RequireIdempotency("configuration.rollback").WithEntityVersion();

        config.ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status428PreconditionRequired);
        return scope;
    }
}
