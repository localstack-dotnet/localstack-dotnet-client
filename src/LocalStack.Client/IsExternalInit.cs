#if NETSTANDARD || NET472
using System.ComponentModel;

namespace System.Runtime.CompilerServices;

/// <summary>The compiler asks for this type when a property has <c>init</c>, and these targets do not have it.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
internal static class IsExternalInit;
#endif
