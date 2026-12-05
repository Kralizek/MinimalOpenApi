#if TRIMMED_STARTUP_WORKAROUND
using System.Diagnostics.CodeAnalysis;

namespace MinimalOpenAPI.Samples.SmokeTest;

/// <summary>
/// Framework workaround for trimmed (not Native AOT) publishing, unrelated to MinimalOpenAPI: ILLink 10.0.15 and
/// 11.0.0 trim the interfaces of <see cref="System.Collections.CollectionBase"/>, which
/// <c>X509Certificate2Collection</c> derives from, so Kestrel startup fails with a <c>TypeLoadException</c>
/// (<c>GetEnumerator</c> has no implementation) in a handwritten <c>CreateSlimBuilder</c> application too.
/// The pattern matches dotnet/runtime#135913; see docs/native-aot-phase5.md. This application also calls
/// <c>AddAntiforgery()</c>, whose Data Protection dependencies happen to keep those interfaces, so it starts
/// without the workaround; the trimmed gate applies it anyway so that it does not depend on that coincidence.
/// </summary>
internal static class TrimmedStartupWorkaround
{
    [DynamicDependency(DynamicallyAccessedMemberTypes.Interfaces, typeof(System.Collections.CollectionBase))]
    internal static void Apply() { }
}
#endif
