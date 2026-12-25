using System;
using System.IO;
using D = System.Collections.Generic.Dictionary<string, object>;
internal sealed class UpdatePolicy
{
    internal const int Normal = 15 * 60 * 1000;
    internal const int Deferred = 60000;
    internal DateTime Last = DateTime.MinValue;
    int failures;
    internal bool CanOpen(DateTime now)
    {
        return now - Last >= TimeSpan.FromMinutes(1);
    }
    internal int Finish(bool success, DateTime now)
    {
        Last = now;
        failures = success ? 0 : Math.Min(3, failures + 1);
        return Normal * (1 << failures);
    }
    internal static D Choose(D manifest, bool beta)
    {
        if (manifest == null)
            throw new InvalidDataException();
        var result = new D(manifest);
        result.Remove("beta");
        result.Remove("preview");
        var test = manifest.Obj("beta");
        if (beta && test != null && test.Count > 0 &&
            new Version(test.S("version")) > new Version(manifest.S("version")))
        {
            result["version"] = test.S("version");
            result["sha256"] = test.S("sha256");
            result["preview"] = true;
        }
        return result;
    }
}
