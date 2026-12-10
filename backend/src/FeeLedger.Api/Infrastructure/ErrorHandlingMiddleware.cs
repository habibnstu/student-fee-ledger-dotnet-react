using System.Text.Json;
using Npgsql;

namespace FeeLedger.Api.Infrastructure;

/// <summary>সব error কে { "code", "message" } আকারে বাংলা বার্তায় ফেরত দেয়।</summary>
public class ErrorHandlingMiddleware
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    // 53300 too_many_connections, 55P03 lock_not_available, 40P01 deadlock_detected, 40001 serialization_failure
    private static readonly HashSet<string> BusySqlStates = new() { "53300", "55P03", "40P01", "40001" };

    private readonly RequestDelegate _next;
    private readonly ILogger<ErrorHandlingMiddleware> _logger;

    public ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);

            // route না মিললে বা method ভুল হলে framework খালি body দেয়; সেখানেও বাংলা বার্তা দিই
            if (!context.Response.HasStarted && context.Response.ContentLength is null
                && string.IsNullOrEmpty(context.Response.ContentType))
            {
                var status = context.Response.StatusCode;
                if (status == 400)
                    await Write(context, 400, new ErrorBody("INVALID_REQUEST", "পাঠানো তথ্য ঠিক নয়। ঘর পূরণ ঠিক আছে কিনা দেখে আবার চেষ্টা করুন।"));
                else if (status == 404)
                    await Write(context, 404, new ErrorBody("NOT_FOUND", "এই ঠিকানা পাওয়া যায়নি।"));
                else if (status == 405)
                    await Write(context, 405, new ErrorBody("METHOD_NOT_ALLOWED", "এই ঠিকানায় এই ধরনের অনুরোধ চলে না।"));
                else if (status == 415)
                    await Write(context, 415, new ErrorBody("UNSUPPORTED_MEDIA_TYPE", "পাঠানো তথ্যের ধরন ঠিক নয়।"));
            }
        }
        catch (AppException ex)
        {
            await Write(context, ex.StatusCode, new ErrorBody(ex.Code, ex.Message));
        }
        catch (BadHttpRequestException ex)
        {
            _logger.LogWarning(ex, "ভুল request");
            await Write(context, 400, new ErrorBody("INVALID_REQUEST", "পাঠানো তথ্য ঠিক নয়। ঘর পূরণ ঠিক আছে কিনা দেখে আবার চেষ্টা করুন।"));
        }
        catch (PostgresException ex) when (BusySqlStates.Contains(ex.SqlState))
        {
            // too many clients, lock অপেক্ষার সময় শেষ, deadlock/serialization — কাজ হয়নি, আবার চেষ্টা করলে হবে
            _logger.LogWarning("Database ব্যস্ত ({SqlState}): {Message}", ex.SqlState, ex.Message);
            await Write(context, 503, new ErrorBody("SERVER_BUSY", "সার্ভার এখন ব্যস্ত। আপনার কাজটি হয়নি, একটু পরে আবার চেষ্টা করুন।"));
        }
        catch (NpgsqlException ex) when (ex is not PostgresException)
        {
            // connection pool ভরা, বা database-এ পৌঁছানো যাচ্ছে না
            _logger.LogError(ex, "Database-এ যুক্ত হওয়া যায়নি");
            await Write(context, 503, new ErrorBody("DB_UNAVAILABLE", "সার্ভার এখন ব্যস্ত বা database-এর সাথে যোগাযোগ করা যাচ্ছে না। আপনার কাজটি হয়নি, একটু পরে আবার চেষ্টা করুন।"));
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "ভুল JSON");
            await Write(context, 400, new ErrorBody("INVALID_JSON", "পাঠানো তথ্য পড়া যায়নি। ঘর পূরণ ঠিক আছে কিনা দেখে আবার চেষ্টা করুন।"));
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // client নিজেই request বাতিল করেছে
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "অপ্রত্যাশিত error");
            await Write(context, 500, new ErrorBody("SERVER_ERROR", "সার্ভারে সমস্যা হয়েছে। একটু পরে আবার চেষ্টা করুন।"));
        }
    }

    private static async Task Write(HttpContext context, int status, ErrorBody body)
    {
        if (context.Response.HasStarted) return;
        context.Response.Clear();
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsync(JsonSerializer.Serialize(body, Json));
    }
}
