namespace Orbita.Application.Models;

/// <summary>A missing command keeps the source; a command with null AccountId removes the source.</summary>
public sealed record TransactionSourceChange(Guid? AccountId);
