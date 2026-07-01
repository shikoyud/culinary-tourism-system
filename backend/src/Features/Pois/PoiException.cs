public class PoiException : Exception
{
    public int StatusCode { get; }

    public PoiException(string message, int statusCode = StatusCodes.Status400BadRequest) : base(message)
    {
        StatusCode = statusCode;
    }
}
