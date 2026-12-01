// Fails to compile if the generator did not run (missing types) or ran twice (duplicate types).
System.Console.WriteLine(
    $"pipeline={PackagingProbe.Pipeline.Name}; documents={PackagingProbe.Pipeline.Documents}; " +
    $"registration={PackagingProbe.Registration.Pipeline}; classes seen by the regular phase={PackagingProbe.Registration.Classes}");

internal static class Marker;
