using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

internal static class FrameWarp {
    internal const string Name = "nvngx_latewarp.dll";
    internal const string Url = "https://github.com/skuza-oss/vodka-runtimes/releases/download/latewarp-310.7/" + Name;
    const string Digest = "4CD075C1602458F731480DB39C8C84965FB15C36E77C5ECC3304A6C199A893D2";
    const int Size = 931952;
    internal static string CacheFile(string root) {
        return Path.Combine(root, "Vodka", "components", "latewarp-310.7", Name);
    }
    internal static bool Valid(string path) {
        try {
            using (var file = File.OpenRead(path))
            using (var sha = SHA256.Create()) {
                if (file.Length != Size || BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "") != Digest) return false;
                using (var cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(path))) {
                    return cert.GetNameInfo(X509NameType.SimpleName, false) == "NVIDIA Corporation";
                }
            }
        } catch (IOException) { return false; }
          catch (UnauthorizedAccessException) { return false; }
          catch (CryptographicException) { return false; }
    }
    static void WriteVerified(Stream input, string target, bool repairCache) {
        Directory.CreateDirectory(Path.GetDirectoryName(target));
        string tmp = target + "." + Guid.NewGuid().ToString("N") + ".dll";
        try {
            using (var file = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                byte[] buffer = new byte[65536];
                int n;
                while ((n = input.Read(buffer, 0, buffer.Length)) != 0) {
                    if (file.Length + n > Size) throw new InvalidDataException("帧变形组件大小异常。");
                    file.Write(buffer, 0, n);
                }
            }
            if (!Valid(tmp)) throw new InvalidDataException("帧变形组件校验失败，请使用 310.7 原版。");
            if (File.Exists(target)) {
                if (repairCache) File.Replace(tmp, target, null);
                else if (!Valid(target)) throw new IOException("已有其他版本的帧变形组件，未覆盖。");
            } else File.Move(tmp, target);
        } finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }
    internal static void Install(string root, string source) {
        string cache = CacheFile(root);
        if (Valid(cache)) return;
        if (source != null) {
            using (var input = File.OpenRead(source)) WriteVerified(input, cache, true);
            return;
        }
        var request = (HttpWebRequest)WebRequest.Create(Url);
        request.UserAgent = "Kim-Launcher";
        request.Timeout = request.ReadWriteTimeout = 30000;
        using (var response = (HttpWebResponse)request.GetResponse()) {
            if (response.ResponseUri.Scheme != Uri.UriSchemeHttps || response.StatusCode != HttpStatusCode.OK)
                throw new WebException("下载帧变形组件失败。");
            using (Stream input = response.GetResponseStream()) WriteVerified(input, cache, true);
        }
    }
    internal static void Deploy(string root, string folder) {
        string target = Path.Combine(folder, "dlss", Name);
        if (Valid(target)) return;
        string cache = CacheFile(root);
        if (Valid(cache)) using (var input = File.OpenRead(cache)) WriteVerified(input, target, false);
    }
}