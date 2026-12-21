using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace OrtakChat {
 internal sealed class DecodedMedia {
  public BitmapSource[] Frames;
  public int[] DelaysMs;
  public int Width;
  public int Height;
  public long EstimatedBytes;
 }

 internal static class MediaLoader {
  static readonly HttpClient Http = CreateClient();
  static readonly object AvatarLock = new object();
  static readonly Dictionary<string, BitmapSource> AvatarCache = new Dictionary<string, BitmapSource>(StringComparer.Ordinal);
  static readonly LinkedList<string> AvatarOrder = new LinkedList<string>();
  static readonly Dictionary<string, DateTime> AvatarMiss = new Dictionary<string, DateTime>(StringComparer.Ordinal);
  static readonly Dictionary<string, Task<BitmapSource>> AvatarInflight = new Dictionary<string, Task<BitmapSource>>(StringComparer.Ordinal);

  static readonly object MediaLock = new object();
  static readonly Dictionary<string, DecodedMedia> MediaCache = new Dictionary<string, DecodedMedia>(StringComparer.Ordinal);
  static readonly LinkedList<string> MediaOrder = new LinkedList<string>();
  static long MediaCacheBytes;
  const long MaxMediaCacheBytes = 48L * 1024 * 1024;
  static readonly Dictionary<string, DateTime> MediaMiss = new Dictionary<string, DateTime>(StringComparer.Ordinal);
  static readonly Dictionary<string, Task<DecodedMedia>> MediaInflight = new Dictionary<string, Task<DecodedMedia>>(StringComparer.Ordinal);

  static HttpClient CreateClient() {
   try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }
   var handler = new HttpClientHandler { AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate };
   var c = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(9) };
   c.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
   return c;
  }

  static bool IsAllowedAvatarUrl(string url) {
   return !string.IsNullOrEmpty(url) && url.Length < 1500 &&
          Uri.TryCreate(url, UriKind.Absolute, out var u) &&
          string.Equals(u.Scheme, "https", StringComparison.OrdinalIgnoreCase);
  }

  static bool IsAllowedMediaUrl(string url) {
   if (string.IsNullOrEmpty(url) || url.Length > 1500) return false;
   if (!Uri.TryCreate(url, UriKind.Absolute, out var u)) return false;
   if (string.Equals(u.Scheme, "https", StringComparison.OrdinalIgnoreCase)) return true;
   return string.Equals(u.Scheme, "http", StringComparison.OrdinalIgnoreCase) &&
          (string.Equals(u.Host, "localhost", StringComparison.OrdinalIgnoreCase) || u.Host == "127.0.0.1") &&
          u.Port == 4850 && u.AbsolutePath.StartsWith("/media/", StringComparison.Ordinal);
  }

  static async Task<byte[]> DownloadBytesAsync(string url, int maxBytes) {
   using (var req = new HttpRequestMessage(HttpMethod.Get, url))
   using (var res = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false)) {
    if (res.StatusCode != HttpStatusCode.OK) return null;
    if (res.Content.Headers.ContentLength.HasValue && res.Content.Headers.ContentLength.Value > maxBytes) return null;
    using (var stream = await res.Content.ReadAsStreamAsync().ConfigureAwait(false))
    using (var ms = new MemoryStream()) {
     var buf = new byte[16384];
     int read, total = 0;
     while ((read = await stream.ReadAsync(buf, 0, buf.Length).ConfigureAwait(false)) > 0) {
      total += read;
      if (total > maxBytes) return null;
      ms.Write(buf, 0, read);
     }
     return total > 0 ? ms.ToArray() : null;
    }
   }
  }

  static BitmapSource ScaleFreeze(BitmapSource src, int maxW, int maxH) {
   if (src == null) return null;
   double sx = src.PixelWidth > maxW ? (double)maxW / src.PixelWidth : 1.0;
   double sy = src.PixelHeight > maxH ? (double)maxH / src.PixelHeight : 1.0;
   double scale = Math.Min(sx, sy);
   BitmapSource result = src;
   if (scale < 0.99) {
    result = new TransformedBitmap(src, new ScaleTransform(scale, scale));
   }
   if (result.CanFreeze) result.Freeze();
   return result;
  }

  static int ReadMetaInt(BitmapMetadata meta, string query, int fallback) {
   try {
    if (meta != null && meta.ContainsQuery(query)) {
     var v = meta.GetQuery(query);
     if (v != null) return Convert.ToInt32(v);
    }
   } catch { }
   return fallback;
  }

  static DecodedMedia DecodeAnimatedOnSta(byte[] bytes, int maxW, int maxH) {
   using (var ms = new MemoryStream(bytes, false)) {
    var decoder = BitmapDecoder.Create(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
    if (decoder.Frames == null || decoder.Frames.Count == 0) return null;

    int canvasW = ReadMetaInt(decoder.Metadata as BitmapMetadata, "/logscrdesc/Width", decoder.Frames[0].PixelWidth);
    int canvasH = ReadMetaInt(decoder.Metadata as BitmapMetadata, "/logscrdesc/Height", decoder.Frames[0].PixelHeight);
    if (canvasW <= 0) canvasW = decoder.Frames[0].PixelWidth;
    if (canvasH <= 0) canvasH = decoder.Frames[0].PixelHeight;

    double scale = Math.Min(1.0, Math.Min((double)maxW / canvasW, (double)maxH / canvasH));
    int outW = Math.Max(1, (int)Math.Round(canvasW * scale));
    int outH = Math.Max(1, (int)Math.Round(canvasH * scale));

    int count = Math.Min(decoder.Frames.Count, 64);
    var frames = new BitmapSource[count];
    var delays = new int[count];
    BitmapSource prevCanvas = null;

    for (int i = 0; i < count; i++) {
     var rawFrame = decoder.Frames[i];
     var fMeta = rawFrame.Metadata as BitmapMetadata;
     int left = ReadMetaInt(fMeta, "/imgdesc/Left", 0);
     int top = ReadMetaInt(fMeta, "/imgdesc/Top", 0);
     int fw = ReadMetaInt(fMeta, "/imgdesc/Width", rawFrame.PixelWidth);
     int fh = ReadMetaInt(fMeta, "/imgdesc/Height", rawFrame.PixelHeight);
     int delayCs = ReadMetaInt(fMeta, "/grctlext/Delay", 8);
     int disposal = ReadMetaInt(fMeta, "/grctlext/Disposal", 0);

     if (fw <= 0) fw = rawFrame.PixelWidth;
     if (fh <= 0) fh = rawFrame.PixelHeight;
     delays[i] = delayCs <= 1 ? 80 : Math.Min(2000, delayCs * 10);

     var dv = new DrawingVisual();
     using (var dc = dv.RenderOpen()) {
      if (prevCanvas != null) dc.DrawImage(prevCanvas, new Rect(0, 0, outW, outH));
      dc.DrawImage(rawFrame, new Rect(left * scale, top * scale, fw * scale, fh * scale));
     }
     var rtb = new RenderTargetBitmap(outW, outH, 96, 96, PixelFormats.Pbgra32);
     rtb.Render(dv);
     rtb.Freeze();
     frames[i] = rtb;

     if (disposal == 2) prevCanvas = null;
     else if (disposal != 3) prevCanvas = rtb;
    }

    return new DecodedMedia {
     Frames = frames,
     DelaysMs = delays,
     Width = outW,
     Height = outH,
     EstimatedBytes = (long)outW * outH * 4 * count
    };
   }
  }

  static async Task<DecodedMedia> DecodeBytesAsync(byte[] bytes, int maxW, int maxH) {
   if (bytes == null || bytes.Length < 12) return null;
   int frameCount;
   BitmapSource singleFrame = null;
   using (var ms = new MemoryStream(bytes, false)) {
    var decoder = BitmapDecoder.Create(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
    frameCount = decoder.Frames != null ? decoder.Frames.Count : 0;
    if (frameCount == 1) singleFrame = ScaleFreeze(decoder.Frames[0], maxW, maxH);
   }
   if (frameCount == 0) return null;
   if (frameCount == 1 && singleFrame != null) {
    return new DecodedMedia {
     Frames = new[] { singleFrame },
     DelaysMs = new[] { 0 },
     Width = singleFrame.PixelWidth,
     Height = singleFrame.PixelHeight,
     EstimatedBytes = (long)singleFrame.PixelWidth * singleFrame.PixelHeight * 4
    };
   }
   var app = Application.Current;
   if (app == null || app.Dispatcher == null) return null;
   return await app.Dispatcher.InvokeAsync(() => DecodeAnimatedOnSta(bytes, maxW, maxH), DispatcherPriority.Background);
  }

  internal static Task<BitmapSource> LoadAvatarAsync(string url) {
   if (!IsAllowedAvatarUrl(url)) return Task.FromResult<BitmapSource>(null);
   lock (AvatarLock) {
    if (AvatarCache.TryGetValue(url, out var cached)) return Task.FromResult(cached);
    if (AvatarMiss.TryGetValue(url, out var ts)) {
     if ((DateTime.UtcNow - ts).TotalMinutes < 5) return Task.FromResult<BitmapSource>(null);
     AvatarMiss.Remove(url);
    }
    if (AvatarInflight.TryGetValue(url, out var pending)) return pending;
    var task = FetchAvatarCoreAsync(url);
    AvatarInflight[url] = task;
    return task;
   }
  }

  static async Task<BitmapSource> FetchAvatarCoreAsync(string url) {
   BitmapSource bmp = null;
   try {
    var bytes = await DownloadBytesAsync(url, 2 * 1024 * 1024).ConfigureAwait(false);
    if (bytes != null) {
     using (var ms = new MemoryStream(bytes, false)) {
      var dec = BitmapDecoder.Create(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
      if (dec.Frames != null && dec.Frames.Count > 0) bmp = ScaleFreeze(dec.Frames[0], 72, 72);
     }
    }
   } catch { bmp = null; }
   lock (AvatarLock) {
    AvatarInflight.Remove(url);
    if (bmp != null) {
     AvatarCache[url] = bmp;
     AvatarOrder.AddLast(url);
     while (AvatarOrder.Count > 120) {
      var old = AvatarOrder.First.Value;
      AvatarOrder.RemoveFirst();
      AvatarCache.Remove(old);
     }
    } else {
     if (AvatarMiss.Count > 240) AvatarMiss.Clear();
     AvatarMiss[url] = DateTime.UtcNow;
    }
   }
   return bmp;
  }

  internal static async Task<DecodedMedia> LoadLargeAsync(string url){
   if(!IsAllowedMediaUrl(url))return null;
   try{
    var bytes=await DownloadBytesAsync(url,6*1024*1024).ConfigureAwait(false);
    if(bytes==null)return null;
    return await DecodeBytesAsync(bytes,1024,768).ConfigureAwait(false);
   }catch{return null;}
  }

  internal static Task<DecodedMedia> LoadMediaAsync(string url) {
   if (!IsAllowedMediaUrl(url)) return Task.FromResult<DecodedMedia>(null);
   lock (MediaLock) {
    if (MediaCache.TryGetValue(url, out var cached)) return Task.FromResult(cached);
    if (MediaMiss.TryGetValue(url, out var ts)) {
     if ((DateTime.UtcNow - ts).TotalMinutes < 2) return Task.FromResult<DecodedMedia>(null);
     MediaMiss.Remove(url);
    }
    if (MediaInflight.TryGetValue(url, out var pending)) return pending;
    var task = FetchMediaCoreAsync(url);
    MediaInflight[url] = task;
    return task;
   }
  }

  static async Task<DecodedMedia> FetchMediaCoreAsync(string url) {
   DecodedMedia decoded = null;
   try {
    var bytes = await DownloadBytesAsync(url, 6 * 1024 * 1024).ConfigureAwait(false);
    if (bytes != null) decoded = await DecodeBytesAsync(bytes, 250, 164).ConfigureAwait(false);
   } catch { decoded = null; }
   lock (MediaLock) {
    MediaInflight.Remove(url);
    if (decoded != null) {
     if (MediaCache.TryGetValue(url, out var existing)) {
      MediaCacheBytes -= existing.EstimatedBytes;
      MediaOrder.Remove(url);
     }
     MediaCache[url] = decoded;
     MediaCacheBytes += decoded.EstimatedBytes;
     MediaOrder.AddLast(url);
     while (MediaOrder.Count > 30 || MediaCacheBytes > MaxMediaCacheBytes) {
      var old = MediaOrder.First.Value;
      MediaOrder.RemoveFirst();
      if (MediaCache.TryGetValue(old, out var removed)) {
       MediaCacheBytes -= removed.EstimatedBytes;
       MediaCache.Remove(old);
      }
     }
    } else {
     if (MediaMiss.Count > 100) MediaMiss.Clear();
     MediaMiss[url] = DateTime.UtcNow;
    }
   }
   return decoded;
  }

  internal static void Attach(Image target, DecodedMedia media, Window owner) {
   if (target == null || media == null || media.Frames == null || media.Frames.Length == 0) return;
   target.Source = media.Frames[0];
   if (media.Frames.Length <= 1) return;

   int idx = 0;
   var timer = new DispatcherTimer(DispatcherPriority.Render) {
    Interval = TimeSpan.FromMilliseconds(Math.Max(30, media.DelaysMs[0]))
   };
   timer.Tick += (s, e) => {
    if (owner != null && owner.WindowState == WindowState.Minimized) return;
    idx = (idx + 1) % media.Frames.Length;
    target.Source = media.Frames[idx];
    timer.Interval = TimeSpan.FromMilliseconds(Math.Max(30, media.DelaysMs[idx]));
   };
   target.Unloaded += (s, e) => timer.Stop();
   target.Loaded += (s, e) => { if (!timer.IsEnabled) timer.Start(); };
   if (target.IsLoaded) timer.Start();
  }

  internal static async Task UploadInternalMediaAsync(string token, string key, string msgId, string mediaKind, string mime, byte[] bytes) {
   if (string.IsNullOrEmpty(token) || string.IsNullOrEmpty(key) || bytes == null || bytes.Length == 0 || bytes.Length > 6 * 1024 * 1024) return;
   try {
    using (var content = new ByteArrayContent(bytes)) {
     content.Headers.ContentType = new MediaTypeHeaderValue(string.IsNullOrEmpty(mime) ? "image/jpeg" : mime);
     using (var req = new HttpRequestMessage(HttpMethod.Post, "http://127.0.0.1:4850/internal-media") { Content = content }) {
      req.Headers.TryAddWithoutValidation("X-Ortak-Token", token);
      req.Headers.TryAddWithoutValidation("X-Media-Key", key);
      req.Headers.TryAddWithoutValidation("X-Message-Id", msgId ?? "");
      req.Headers.TryAddWithoutValidation("X-Media-Kind", mediaKind ?? "image");
      using (var res = await Http.SendAsync(req).ConfigureAwait(false)) { }
     }
    }
   } catch { }
  }
 }
}
