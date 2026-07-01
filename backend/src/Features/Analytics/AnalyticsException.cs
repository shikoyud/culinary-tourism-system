public class AnalyticsException : Exception
{
    public int StatusCode { get; }

    public AnalyticsException(string message, int statusCode = StatusCodes.Status400BadRequest) : base(message)
    {
        StatusCode = statusCode;
    }
}
