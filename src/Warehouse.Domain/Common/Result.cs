namespace Warehouse.Domain.Common;

// Either a value or one or more business errors, never both.
// Holds a list (not a single error) so a caller can report every invalid line at once.
public sealed class Result<T>
{
    private readonly T? _value;

    private Result(T value)
    {
        _value = value;
        Errors = [];
    }

    private Result(IReadOnlyList<Error> errors) => Errors = errors;

    public IReadOnlyList<Error> Errors { get; }

    public bool IsSuccess => Errors.Count == 0;

    public bool IsFailure => !IsSuccess;

    // Reading Value of a failure is a programming mistake, not a business error.
    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException("Cannot read the value of a failed result.");

    public static Result<T> Success(T value) => new(value);

    public static Result<T> Failure(IReadOnlyList<Error> errors) =>
        errors.Count > 0
            ? new(errors)
            : throw new ArgumentException("A failure needs at least one error.", nameof(errors));
}
