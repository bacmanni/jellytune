using System.Net;
using JellyTune.Shared.Services;

namespace JellyTune.Shared.Handlers;

public class HttpClientExceptionHandler : DelegatingHandler
{
    private readonly IConfigurationService _configurationService;

    public HttpClientExceptionHandler(IConfigurationService configurationService)
    {
        _configurationService = configurationService;
    }
    
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var totalRetries = _configurationService.Get().RetryCount;
        var tries = 0;
        
        while (tries <= totalRetries)
        {
            try
            {
                var response = await base.SendAsync(request, cancellationToken);
                if (response.StatusCode.Equals(HttpStatusCode.NotFound))
                {
                    Console.WriteLine($"Request failed with status code {response.StatusCode}");
                    response.Content = new StringContent(string.Empty);
                    response.StatusCode = HttpStatusCode.Accepted;
                    return response;
                }

                if (!response.IsSuccessStatusCode)
                {
                    if (tries == totalRetries)
                        return response;
                    
                    Console.WriteLine($"Request failed with status code {response.StatusCode}");
                    await Task.Delay(2000, cancellationToken);
                    tries++;
                    continue;
                }

                return response;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Request failed with: {ex.Message}");

                if (tries == totalRetries)
                {
                    return new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent(string.Empty) };
                }
                
                tries++;
            }
        }

        throw new ApplicationException("HTTP request failed");
    }
}