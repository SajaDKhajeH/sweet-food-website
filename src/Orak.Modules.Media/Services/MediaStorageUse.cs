namespace Orak.Modules.Media.Services;

/// <param name="Count">Images in the library.</param>
/// <param name="SizeBytes">Everything stored for them, every size counted.</param>
public sealed record MediaStorageUse(int Count, long SizeBytes);
