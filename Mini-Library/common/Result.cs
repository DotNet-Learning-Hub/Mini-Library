namespace Mini_Library.common;
public class Result<T>
{
    public bool IsSuccess { get; }
    public string? Message { get; }
    public T? Data { get; }
    private Result(bool isSuccess, string? message, T? data)
    {
        IsSuccess = isSuccess;
        Message = message;
        Data = data;
    }
    public static Result<T> Success(T data, string? message = null)
        => new Result<T>(true, message, data);
    public static Result<T> Failure(string message)
        => new Result<T>(false, message, default);
}
