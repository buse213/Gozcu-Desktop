namespace Gozcu.Scanner.Models;

public record ProcessInfo(int Pid, string Name, string? Path);

public enum SignatureStatus { Valid, NotSigned, Invalid, Unknown }

public record SignatureResult(SignatureStatus Status, string? Publisher);

public record ProcessScanResult(ProcessInfo Process, SignatureResult Signature);
