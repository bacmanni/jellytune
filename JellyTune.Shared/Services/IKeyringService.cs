namespace JellyTune.Shared.Services;

public interface IKeyringService
{
    void StorePasswordAsync(string server, string username, string password);

    string? GetPasswordAsync(string server, string username);

    void DeletePasswordAsync(string server, string username);
}