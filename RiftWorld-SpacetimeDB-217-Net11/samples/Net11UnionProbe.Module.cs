using SpacetimeDB;

// This deliberately small probe compiles a native C# 15 union in the
// SpacetimeDB module. It adds no tables and does not change existing reducers.
internal sealed record RiftWorldNet11Allowed(string Message);
internal sealed record RiftWorldNet11Denied(string Message);
internal union RiftWorldNet11Decision(
    RiftWorldNet11Allowed,
    RiftWorldNet11Denied);

internal static class RiftWorldNet11UnionProbe
{
    internal static string Describe(RiftWorldNet11Decision decision) => decision switch
    {
        RiftWorldNet11Allowed allowed => allowed.Message,
        RiftWorldNet11Denied denied => denied.Message,
        _ => "Unknown gate decision"
    };
}

public static partial class Module
{
    [SpacetimeDB.Reducer]
    public static void RiftWorldNet11CSharp15UnionProbe(ReducerContext ctx, bool allow)
    {
        RiftWorldNet11Decision decision = allow
            ? new RiftWorldNet11Allowed("C# 15 union says gate admission allowed")
            : new RiftWorldNet11Denied("C# 15 union says gate admission denied");

        Log.Info(RiftWorldNet11UnionProbe.Describe(decision));
    }
}
