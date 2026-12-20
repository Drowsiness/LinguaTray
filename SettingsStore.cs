using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LinguaTray;

internal sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _directory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LinguaTray");

    private string SettingsPath => Path.Combine(_directory, "settings.json");
    private string SecretsPath => Path.Combine(_directory, "credentials.dat");

    internal AppSettings LoadSettings()
    {
        try
        {
            if (File.Exists(SettingsPath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsPath), JsonOptions) ?? new AppSettings();
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
        {
        }

        return new AppSettings();
    }

    internal ProviderSecrets LoadSecrets()
    {
        try
        {
            if (File.Exists(SecretsPath))
            {
                var encrypted = File.ReadAllBytes(SecretsPath);
                var plaintext = Unprotect(encrypted);
                try
                {
                    return JsonSerializer.Deserialize<ProviderSecrets>(Encoding.UTF8.GetString(plaintext)) ?? new ProviderSecrets();
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(plaintext);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException or CryptographicException or Win32Exception)
        {
        }

        return new ProviderSecrets();
    }

    internal void Save(AppSettings settings, ProviderSecrets secrets)
    {
        Directory.CreateDirectory(_directory);
        WriteAtomically(SettingsPath, JsonSerializer.Serialize(settings, JsonOptions));

        var plaintext = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(secrets));
        try
        {
            var encrypted = Protect(plaintext);
            var temporaryPath = SecretsPath + ".tmp";
            File.WriteAllBytes(temporaryPath, encrypted);
            File.Move(temporaryPath, SecretsPath, overwrite: true);
            CryptographicOperations.ZeroMemory(encrypted);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    private static void WriteAtomically(string path, string contents)
    {
        var temporaryPath = path + ".tmp";
        File.WriteAllText(temporaryPath, contents, Encoding.UTF8);
        File.Move(temporaryPath, path, overwrite: true);
    }

    private static byte[] Protect(byte[] value) => Transform(value, protect: true);
    private static byte[] Unprotect(byte[] value) => Transform(value, protect: false);

    private static byte[] Transform(byte[] value, bool protect)
    {
        var inputMemory = Marshal.AllocHGlobal(value.Length);
        Marshal.Copy(value, 0, inputMemory, value.Length);
        var input = new NativeMethods.DataBlob { Length = value.Length, Data = inputMemory };
        NativeMethods.DataBlob output;
        try
        {
            var succeeded = protect
                ? NativeMethods.CryptProtectData(ref input, "LinguaTray credentials", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, out output)
                : NativeMethods.CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, out output);
            if (!succeeded)
                throw new Win32Exception(Marshal.GetLastWin32Error());

            var result = new byte[output.Length];
            Marshal.Copy(output.Data, result, 0, output.Length);
            NativeMethods.LocalFree(output.Data);
            return result;
        }
        finally
        {
            for (var index = 0; index < value.Length; index++) Marshal.WriteByte(inputMemory, index, 0);
            Marshal.FreeHGlobal(inputMemory);
        }
    }
}
