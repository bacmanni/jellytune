using System.IO.Abstractions;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using JellyTune.Shared.Events;
using JellyTune.Shared.Models;

namespace JellyTune.Shared.Services;

public class ConfigurationService(IKeyringService keyringService, IFileSystem fileSystem, ApplicationInfo applicationInfo, string? configurationDir, string? cacheDir) : IConfigurationService
{
    private readonly ApplicationInfo _applicationInfo = applicationInfo;
    private readonly string _keySalt = "37cee24e-26a3-4a71-8e92-3bb5cecfcbc3";
    private Configuration? _previousValues;
    private readonly Configuration _configuration = new();

    public ApplicationInfo ApplicationInfo => _applicationInfo;

    /// <summary>
    /// Occurs when the configuration object is saved
    /// </summary>
    public event EventHandler<ConfigurationArgs>? OnSaved;

    /// <summary>
    /// Saves the configuration file
    /// </summary>
    public Dictionary<string, (object? Previous, object? Current)> Save()
    {
        var filename = GetFilename();
        
        var configuration = _configuration.ShallowCopy();
        
        // Handle old password and store it to new
        keyringService.StorePasswordAsync(configuration.ServerUrl, configuration.Username, configuration.Password);
        configuration.Password = string.Empty;
        var json = JsonSerializer.Serialize(configuration,  options: new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.Create(UnicodeRanges.All) });
        
        fileSystem.File.WriteAllText(filename, json);
        
        // Check changed values
        var args = new ConfigurationArgs(configuration);
        
        var properties = typeof(Configuration).GetProperties();
        foreach (var property in properties)
        {
            if (property.Name == "Password") continue;
            
            var previousValue = _previousValues != null ? property.GetValue(_previousValues) : null;
            var currentValue = property.GetValue(configuration);
            
            if (previousValue == null || !previousValue.Equals(currentValue))
            {
                args.Changes.TryAdd(property.Name, (previousValue, currentValue));
            }
        }

        _previousValues = configuration;
        OnSaved?.Invoke(this, args);
        return args.Changes;
    }

    /// <summary>
    /// Load configuration from file
    /// </summary>
    public void Load()
    {
        var filename = GetFilename();
        if (!fileSystem.File.Exists(filename))
        {
            CreateConfigurationFile(filename);
        }
        
        var json = fileSystem.File.ReadAllText(filename);
        
        if (!string.IsNullOrEmpty(json))
        {
            var configuration = JsonSerializer.Deserialize<Configuration>(json);

            if (configuration != null)
            {
                var properties = typeof(Configuration).GetProperties();
                foreach (var property in properties)
                {
                    property.SetValue(_configuration, property.GetValue(configuration));
                }

                try
                {
                    var password = !string.IsNullOrEmpty(configuration.Password) ? Decrypt(configuration.Password) : keyringService.GetPasswordAsync(_configuration.ServerUrl, _configuration.Username);
                    _configuration.Password = password;
                }
                catch (Exception e)
                {
                    Console.WriteLine($"Decrypting password failed: {e}");
                    _configuration.Password = null;
                }
                
                _previousValues = _configuration.ShallowCopy();
            }
        }
    }

    private byte[] DeriveKeyFromGuid(string deviceId)
    {
        var input = Encoding.UTF8.GetBytes(deviceId);
        var salt = Encoding.UTF8.GetBytes(_keySalt);

        using var hmac = new HMACSHA256(salt);
        var keyBytes = hmac.ComputeHash(input);

        return keyBytes;
    }
    
    private string? Decrypt(string? encrypted)
    {
        if (encrypted == null) return null;

        if (_configuration.DeviceId == null) throw new Exception("Device Id missing!");
        
        var key = DeriveKeyFromGuid(_configuration.DeviceId);
        var aes = new AesGcm(key, 16);

        var combined = Convert.FromBase64String(encrypted);

        var nonce = new byte[12];
        var tag = new byte[16];
        var ciphertext = new byte[combined.Length - nonce.Length - tag.Length];

        Buffer.BlockCopy(combined, 0, nonce, 0, nonce.Length);
        Buffer.BlockCopy(combined, nonce.Length, ciphertext, 0, ciphertext.Length);
        Buffer.BlockCopy(combined, nonce.Length + ciphertext.Length, tag, 0, tag.Length);

        var plaintextBytes = new byte[ciphertext.Length];
        aes.Decrypt(nonce, ciphertext, tag, plaintextBytes);

        return Encoding.UTF8.GetString(plaintextBytes);
    }
    
    private string? Encrypt(string? password)
    {
        if (password == null) return null;
        
        if (_configuration.DeviceId == null) throw new Exception("Device Id missing!");
        
        var key = DeriveKeyFromGuid(_configuration.DeviceId);
        var aes = new AesGcm(key, 16);

        var nonce = new byte[12];
        RandomNumberGenerator.Fill(nonce);

        var plaintextBytes = Encoding.UTF8.GetBytes(password);
        var ciphertext = new byte[plaintextBytes.Length];
        var tag = new byte[16];

        aes.Encrypt(nonce, plaintextBytes, ciphertext, tag);

        // Combine nonce + ciphertext + tag
        var combined = new byte[nonce.Length + ciphertext.Length + tag.Length];
        Buffer.BlockCopy(nonce, 0, combined, 0, nonce.Length);
        Buffer.BlockCopy(ciphertext, 0, combined, nonce.Length, ciphertext.Length);
        Buffer.BlockCopy(tag, 0, combined, nonce.Length + ciphertext.Length, tag.Length);

        return Convert.ToBase64String(combined);
    }
    
    /// <summary>
    /// Get application configuration file directory
    /// </summary>
    /// <returns></returns>
    public string? GetConfigurationDirectory()
    {
        var platform = GetOsPlatform();
        if (platform == OSPlatform.Linux)
        {
            return $"{configurationDir}/jellytune";
        }

        if (platform == OSPlatform.OSX)
        {
            return $"/Users/{Environment.UserName}/.jellytune";
        }

        throw new PlatformNotSupportedException();
    }

    /// <summary>
    /// Get application cache directory
    /// </summary>
    /// <returns></returns>
    public string? GetCacheDirectory()
    {
        var platform = GetOsPlatform();
        if (platform == OSPlatform.Linux)
        {
            return cacheDir;
        }

        if (platform == OSPlatform.OSX)
        {
            return $"/Users/{Environment.UserName}/.jellytune";
        }

        throw new PlatformNotSupportedException();
    }
    
    /// <summary>
    /// Get stored configuration
    /// </summary>
    /// <returns></returns>
    public Configuration Get()
    {
        return _configuration;
    }

    /// <summary>
    /// Is currently running platform
    /// </summary>
    /// <param name="platform"></param>
    /// <returns></returns>
    public bool IsPlatform(OSPlatform platform)
    {
        return platform == GetOsPlatform();
    }

    /// <summary>
    /// Update configuration
    /// </summary>
    /// <param name="configuration"></param>
    public void Set(Configuration configuration)
    {
        var properties = typeof(Configuration).GetProperties();
        foreach (var property in properties)
        {
            property.SetValue(_configuration, property.GetValue(configuration));
        }
    }

    /// <summary>
    /// Set value in configuration with key
    /// </summary>
    /// <param name="key"></param>
    /// <param name="value"></param>
    /// <typeparam name="T"></typeparam>
    public void Set<T>(string key, T value)
    {
        var properties = typeof(Configuration).GetProperties();
        foreach (var property in properties)
        {
            if (property.Name == key)
            {
                property.SetValue(_configuration, value);
            }
        }
    }
    
    public T? Get<T>(string key)
    {
        var properties = typeof(Configuration).GetProperties();
        foreach (var property in properties)
        {
            if (property.Name == key)
            {
                var value = property.GetValue(_configuration);
                return value != null ? (T)value : default;
            }
        }

        return default;
    }

    private void CreateConfigurationFile(string filename)
    {
        try
        {
            var dir = fileSystem.Path.GetDirectoryName(filename);
            if (dir is not null && !fileSystem.Directory.Exists(dir))
                fileSystem.Directory.CreateDirectory(dir);

            if (!fileSystem.File.Exists(filename))
            {
                fileSystem.File.CreateText(filename).Close();
                _configuration.DeviceId = Guid.NewGuid().ToString();
                Save();
            }
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            throw;
        }
    }
    private string GetFilename()
    {
        var platform = GetOsPlatform();
        if (platform == OSPlatform.Linux)
        {
            return $"{GetConfigurationDirectory()}/configuration.json";
        }

        if (platform == OSPlatform.OSX)
        {
            return $"{GetConfigurationDirectory()}/configuration.json";
        }

        if (platform == OSPlatform.Windows)
        {
            return $"{GetConfigurationDirectory()}/configuration.json";
        }

        throw new PlatformNotSupportedException();
    }
    private OSPlatform GetOsPlatform()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            return OSPlatform.Windows;

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            return OSPlatform.Linux;

        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            return OSPlatform.OSX;

        throw new Exception("Unsupported OS Platform");
    }
}