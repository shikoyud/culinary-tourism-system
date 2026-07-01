public class TourException : Exception
{
    public int StatusCode { get; }

    public TourException(string message, int statusCode = StatusCodes.Status400BadRequest) : base(message)
    {
        StatusCode = statusCode;
    }
}
