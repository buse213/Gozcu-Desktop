namespace Gozcu.Detection.Models;

public sealed record TrustedEntry(
string FilePath,
string FileHash,
string Publisher,
DateTime TrustedAtUtc
);
