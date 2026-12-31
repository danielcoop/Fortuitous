using System.ComponentModel;

namespace System.Runtime.CompilerServices
{
    /// <summary>
    /// Allows <c>init</c> accessors on netstandard2.1, which does not include this type
    /// (ARCHITECTURE.md §9).
    /// </summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    internal static class IsExternalInit
    {
    }
}
