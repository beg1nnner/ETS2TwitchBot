using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace EtsBot;

/// <summary>DPAPI CurrentUser: токены доступны только тому же пользователю Windows.</summary>
public static class SecretStorage
{
    private const string Prefix = "dpapi:v1:";
    [StructLayout(LayoutKind.Sequential)] private struct Blob { public int Size; public IntPtr Data; }
    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData(ref Blob input, string? description, IntPtr entropy, IntPtr reserved, IntPtr prompt, uint flags, out Blob output);
    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptUnprotectData(ref Blob input, IntPtr description, IntPtr entropy, IntPtr reserved, IntPtr prompt, uint flags, out Blob output);
    [DllImport("kernel32.dll")] private static extern IntPtr LocalFree(IntPtr hMem);
    private static byte[] Transform(byte[] bytes, bool encrypt)
    {
        var input = new Blob { Size = bytes.Length, Data = Marshal.AllocHGlobal(bytes.Length) };
        Blob output = default;
        try
        {
            Marshal.Copy(bytes,0,input.Data,bytes.Length);
            bool ok = encrypt
                ? CryptProtectData(ref input,null,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,1,out output)
                : CryptUnprotectData(ref input,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,1,out output);
            if (!ok) throw new Win32Exception(Marshal.GetLastWin32Error());
            var result = new byte[output.Size]; Marshal.Copy(output.Data,result,0,result.Length); return result;
        }
        finally
        {
            for(int i=0;i<bytes.Length;i++) Marshal.WriteByte(input.Data,i,0);
            Marshal.FreeHGlobal(input.Data);
            if(output.Data != IntPtr.Zero) { for(int i=0;i<output.Size;i++) Marshal.WriteByte(output.Data,i,0); LocalFree(output.Data); }
        }
    }
    public static string Protect(string value) => string.IsNullOrEmpty(value) ? "" : Prefix + Convert.ToBase64String(Transform(Encoding.UTF8.GetBytes(value),true));
    public static string Read(string value) => value.StartsWith(Prefix,StringComparison.Ordinal) ? Encoding.UTF8.GetString(Transform(Convert.FromBase64String(value[Prefix.Length..]),false)) : value;
    public static string ReadTokenFile(string path)
    {
        var value=File.ReadAllText(path);
        var decoded=Read(value);
        if (!value.StartsWith(Prefix,StringComparison.Ordinal)) WriteTokenFile(path,decoded);
        return decoded;
    }
    public static void WriteTokenFile(string path,string json) => AtomicWrite(path,Protect(json));
    public static void AtomicWrite(string path,string text)
    {
        var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try { File.WriteAllText(tmp,text); File.Move(tmp,path,true); }
        finally { if(File.Exists(tmp)) File.Delete(tmp); }
    }
    public static string SettingsJson(string json, bool encrypt, bool publicCopy=false)
    {
        var root=JsonNode.Parse(json) as JsonObject ?? throw new JsonException("Настройки не являются объектом");
        foreach(var name in new[]{"Twitch","Donations"})
        {
            if(root[name] is not JsonObject section) continue;
            if(publicCopy) { section["ClientId"]=""; section["ClientSecret"]=""; continue; }
            var value=section["ClientSecret"]?.GetValue<string>() ?? "";
            if(encrypt)section["ClientSecret"]=Protect(value);
            else { try { section["ClientSecret"]=Read(value); } catch { section["ClientSecret"]=""; Log.Warn("Настройки","Секрет "+name+" не читается в текущей учётной записи Windows — введи его заново"); } }
        }
        return root.ToJsonString(new JsonSerializerOptions{WriteIndented=true,TypeInfoResolver=new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver(),Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping});
    }
}
