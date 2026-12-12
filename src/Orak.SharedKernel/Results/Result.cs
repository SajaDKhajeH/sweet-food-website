namespace Orak.SharedKernel.Results;

/// <summary>Outcome of an operation whose failure is expected (validation, not found, conflict…).</summary>
public class Result
{
    protected Result(Error? error) => Error = error;

    public Error? Error { get; }

    public bool IsSuccess => Error is null;

    public static Result Success() => new(null);

    public static Result Failure(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new(error);
    }

    public static Result<T> Success<T>(T value) => Result<T>.Ok(value);

    public static Result<T> Failure<T>(Error error) => Result<T>.Fail(error);
}
