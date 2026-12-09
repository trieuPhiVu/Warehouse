namespace Warehouse.Domain.Common;

// A business error. Code is stable and machine-readable (the API will map it to
// ProblemDetails); Message is for humans and may change.
public sealed record Error(string Code, string Message);
