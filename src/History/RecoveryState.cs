using System.Threading;
namespace IamgriBetter.History;
internal sealed class RecoveryState
{
    private int generation, restored;
    internal bool Pending => Volatile.Read(ref generation)!=Volatile.Read(ref restored);
    internal void Mark() => Interlocked.Increment(ref generation);
    internal int Capture() => Volatile.Read(ref generation);
    internal void Complete(int token) => Volatile.Write(ref restored,token);
}
