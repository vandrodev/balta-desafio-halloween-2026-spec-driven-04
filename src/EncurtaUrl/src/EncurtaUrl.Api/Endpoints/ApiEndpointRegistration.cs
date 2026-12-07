namespace EncurtaUrl.Api.Endpoints;

public static class ApiEndpointRegistration
{
    public static IEndpointRouteBuilder MapApiEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapShortUrlEndpoints();

        return app;
    }
}
