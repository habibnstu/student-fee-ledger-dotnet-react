namespace FeeLedger.Api.Infrastructure;

/// <summary>ব্যবহারকারীকে দেখানোর মতো বাংলা বার্তাসহ নিয়ন্ত্রিত error।</summary>
public class AppException : Exception
{
    public int StatusCode { get; }
    public string Code { get; }

    public AppException(int statusCode, string code, string message) : base(message)
    {
        StatusCode = statusCode;
        Code = code;
    }

    public static AppException BadRequest(string code, string message) => new(400, code, message);
    public static AppException NotFound(string code, string message) => new(404, code, message);
    public static AppException Conflict(string code, string message) => new(409, code, message);
    public static AppException Unprocessable(string code, string message) => new(422, code, message);
}

public record ErrorBody(string Code, string Message);
