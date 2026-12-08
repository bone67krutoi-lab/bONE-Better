using System;
namespace IamgriBetter.History;

internal static class FeatureAttachment
{
    // Feature capability failures are isolated to this core generation. Callers
    // initialize each feature once, rather than retrying/unpatching all of them.
    internal static bool Run(string name,Action attach,Action<string> warn)
    {
        try { attach();return true; }
        catch(Exception e) { warn("[Better/Compatibility] "+name+" unavailable in this skin generation: "+e.GetBaseException().Message);return false; }
    }
}
