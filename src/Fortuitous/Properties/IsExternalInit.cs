using System.ComponentModel;

namespace System.Runtime.CompilerServices
{
    /// <summary>
    /// Polyfill enabling <c>init</c> accessors on netstandard2.1, which does not ship this type.
    /// See ARCHITECTURE.md §9.
    /// </summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    internal static class IsExternalInit
    {
    }
}
