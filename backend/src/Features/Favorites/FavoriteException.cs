public class FavoriteException : Exception
{
    public int StatusCode { get; }

    public FavoriteException(string message, int statusCode = StatusCodes.Status400BadRequest) : base(message)
    {
        StatusCode = statusCode;
    }
}
