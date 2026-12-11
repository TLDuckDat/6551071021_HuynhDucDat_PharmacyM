using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PharmacyManagement.Services;

// Quản lý lưu và mã hóa mật khẩu đăng nhập vào LocalAppData theo từng tài khoản
public class CredentialStoreService
{
    // Chuỗi muối riêng của app dùng kèm Windows DPAPI khi mã hóa/giải mã
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("PharmacyManagement.LoginCredentials.v1");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    // Đường dẫn tệp credentials.json trong %LocalAppData%\PharmacyManagement
    public string StorageFilePath { get; }

    public CredentialStoreService()
    {
        var appDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PharmacyManagement");
        Directory.CreateDirectory(appDataDir);
        StorageFilePath = Path.Combine(appDataDir, "credentials.json");
    }

    // Nạp tài khoản và mật khẩu của lần đăng nhập có ghi nhớ gần nhất
    public (string Username, string Password)? LoadLastCredential()
    {
        var store = ReadStore();
        if (string.IsNullOrWhiteSpace(store.LastUsername))
        {
            return null;
        }

        var password = TryGetPassword(store, store.LastUsername);
        return password is null ? null : (store.LastUsername, password);
    }

    // Lấy mật khẩu đã lưu tương ứng với một tên đăng nhập
    public string? GetSavedPassword(string username)
    {
        var key = NormalizeUsername(username);
        if (string.IsNullOrEmpty(key)) return null;

        var store = ReadStore();
        return TryGetPassword(store, key);
    }

    // Mã hóa mật khẩu và lưu theo tên đăng nhập, đồng thời ghi nhận user gần nhất
    public void Save(string username, string password)
    {
        var key = NormalizeUsername(username);
        if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(password)) return;

        var store = ReadStore();
        store.Entries[key] = ProtectToBase64(password);
        store.LastUsername = key;
        WriteStore(store);
    }

    // Xóa mật khẩu đã lưu của một tài khoản
    public void Remove(string username)
    {
        var key = NormalizeUsername(username);
        if (string.IsNullOrEmpty(key)) return;

        var store = ReadStore();
        bool changed = store.Entries.Remove(key);
        if (string.Equals(store.LastUsername, key, StringComparison.OrdinalIgnoreCase))
        {
            store.LastUsername = null;
            changed = true;
        }

        if (changed)
        {
            WriteStore(store);
        }
    }

    // Chuẩn hóa tên đăng nhập: bỏ khoảng trắng thừa và chuyển sang chữ thường
    private static string NormalizeUsername(string username) =>
        (username ?? string.Empty).Trim().ToLowerInvariant();

    private static string? TryGetPassword(CredentialStoreData store, string normalizedUsername)
    {
        if (!store.Entries.TryGetValue(normalizedUsername, out var protectedBase64) ||
            string.IsNullOrWhiteSpace(protectedBase64))
        {
            return null;
        }

        return UnprotectFromBase64(protectedBase64);
    }

    // Đọc danh sách tài khoản đã lưu từ tệp JSON
    private CredentialStoreData ReadStore()
    {
        try
        {
            if (!File.Exists(StorageFilePath))
            {
                return new CredentialStoreData();
            }

            var json = File.ReadAllText(StorageFilePath, Encoding.UTF8);
            var data = JsonSerializer.Deserialize<CredentialStoreData>(json, JsonOptions);
            if (data is null)
            {
                return new CredentialStoreData();
            }

            // Đảm bảo khóa Dictionary không phân biệt hoa/thường
            var normalized = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (data.Entries is not null)
            {
                foreach (var kv in data.Entries)
                {
                    var key = NormalizeUsername(kv.Key);
                    if (!string.IsNullOrEmpty(key) && !string.IsNullOrWhiteSpace(kv.Value))
                    {
                        normalized[key] = kv.Value;
                    }
                }
            }

            return new CredentialStoreData
            {
                LastUsername = string.IsNullOrWhiteSpace(data.LastUsername)
                    ? null
                    : NormalizeUsername(data.LastUsername),
                Entries = normalized
            };
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[CredentialStore Read Error] {ex.Message}");
            return new CredentialStoreData();
        }
    }

    // Ghi dữ liệu tài khoản đã mã hóa xuống tệp JSON trong LocalAppData
    private void WriteStore(CredentialStoreData data)
    {
        try
        {
            var dir = Path.GetDirectoryName(StorageFilePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var json = JsonSerializer.Serialize(data, JsonOptions);
            File.WriteAllText(StorageFilePath, json, Encoding.UTF8);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[CredentialStore Write Error] {ex.Message}");
        }
    }

    // Mã hóa chuỗi mật khẩu sang Base64 bằng Windows DPAPI cho user hiện tại
    private static string ProtectToBase64(string plainText)
    {
        byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);
        try
        {
            byte[] protectedBytes = OperatingSystem.IsWindows()
                ? DpapiProtect(plainBytes, Entropy)
                : plainBytes;
            return Convert.ToBase64String(protectedBytes);
        }
        finally
        {
            // Xóa vùng nhớ chứa mật khẩu gốc sau khi mã hóa
            CryptographicOperations.ZeroMemory(plainBytes);
        }
    }

    // Giải mã chuỗi Base64 về mật khẩu gốc
    private static string? UnprotectFromBase64(string protectedBase64)
    {
        try
        {
            byte[] protectedBytes = Convert.FromBase64String(protectedBase64);
            byte[] plainBytes = OperatingSystem.IsWindows()
                ? DpapiUnprotect(protectedBytes, Entropy)
                : protectedBytes;
            try
            {
                return Encoding.UTF8.GetString(plainBytes);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(plainBytes);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[CredentialStore Decrypt Error] {ex.Message}");
            return null;
        }
    }

    // --- Windows DPAPI qua crypt32.dll ---
    private const int CryptProtectUiForbidden = 0x1;

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int cbData;
        public IntPtr pbData;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData(
        ref DataBlob pDataIn,
        string? szDataDescr,
        ref DataBlob pOptionalEntropy,
        IntPtr pvReserved,
        IntPtr pPromptStruct,
        int dwFlags,
        out DataBlob pDataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptUnprotectData(
        ref DataBlob pDataIn,
        IntPtr ppszDataDescr,
        ref DataBlob pOptionalEntropy,
        IntPtr pvReserved,
        IntPtr pPromptStruct,
        int dwFlags,
        out DataBlob pDataOut);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr LocalFree(IntPtr hMem);

    // Gọi API Windows để mã hóa mảng byte theo tài khoản Windows hiện tại
    private static byte[] DpapiProtect(byte[] data, byte[] entropy)
    {
        var inBlob = CreateBlob(data);
        var entropyBlob = CreateBlob(entropy);
        DataBlob outBlob = default;
        try
        {
            if (!CryptProtectData(ref inBlob, null, ref entropyBlob, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out outBlob))
            {
                throw new CryptographicException(Marshal.GetLastWin32Error());
            }

            var result = new byte[outBlob.cbData];
            Marshal.Copy(outBlob.pbData, result, 0, outBlob.cbData);
            return result;
        }
        finally
        {
            // Giải phóng toàn bộ bộ nhớ unmanaged đã cấp phát
            if (inBlob.pbData != IntPtr.Zero) Marshal.FreeHGlobal(inBlob.pbData);
            if (entropyBlob.pbData != IntPtr.Zero) Marshal.FreeHGlobal(entropyBlob.pbData);
            if (outBlob.pbData != IntPtr.Zero) LocalFree(outBlob.pbData);
        }
    }

    // Gọi API Windows để giải mã mảng byte đã mã hóa bằng DPAPI
    private static byte[] DpapiUnprotect(byte[] data, byte[] entropy)
    {
        var inBlob = CreateBlob(data);
        var entropyBlob = CreateBlob(entropy);
        DataBlob outBlob = default;
        try
        {
            if (!CryptUnprotectData(ref inBlob, IntPtr.Zero, ref entropyBlob, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out outBlob))
            {
                throw new CryptographicException(Marshal.GetLastWin32Error());
            }

            var result = new byte[outBlob.cbData];
            Marshal.Copy(outBlob.pbData, result, 0, outBlob.cbData);
            return result;
        }
        finally
        {
            if (inBlob.pbData != IntPtr.Zero) Marshal.FreeHGlobal(inBlob.pbData);
            if (entropyBlob.pbData != IntPtr.Zero) Marshal.FreeHGlobal(entropyBlob.pbData);
            if (outBlob.pbData != IntPtr.Zero) LocalFree(outBlob.pbData);
        }
    }

    private static DataBlob CreateBlob(byte[] bytes)
    {
        var ptr = Marshal.AllocHGlobal(bytes.Length);
        Marshal.Copy(bytes, 0, ptr, bytes.Length);
        return new DataBlob { cbData = bytes.Length, pbData = ptr };
    }

    // Cấu trúc lưu trữ JSON trong credentials.json
    private sealed class CredentialStoreData
    {
        public string? LastUsername { get; set; }
        public Dictionary<string, string> Entries { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }
}
