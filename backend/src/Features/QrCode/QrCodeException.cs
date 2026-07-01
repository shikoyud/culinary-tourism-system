public class QrCodeException : Exception
{
    public int StatusCode { get; }

    public QrCodeException(string message, int statusCode = StatusCodes.Status400BadRequest) : base(message)
    {
        StatusCode = statusCode;
    }
}
