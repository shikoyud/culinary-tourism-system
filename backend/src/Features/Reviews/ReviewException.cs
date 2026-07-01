public class ReviewException : Exception
{
    public int StatusCode { get; }

    public ReviewException(string message, int statusCode = StatusCodes.Status400BadRequest) : base(message)
    {
        StatusCode = statusCode;
    }
}
