public class ShopException : Exception
{
    public int StatusCode { get; }

    public ShopException(string message, int statusCode = StatusCodes.Status400BadRequest) : base(message)
    {
        StatusCode = statusCode;
    }
}
