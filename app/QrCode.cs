using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace OrtakChat {
 internal static class QrCode {
  const string AlphaCharset = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:";

  struct Spec {
   public int Version, Size, DataCodewords, EcPerBlock, Blocks;
  }

  static readonly Spec[] SpecsM = {
   new Spec { Version = 1, Size = 21, DataCodewords = 16, EcPerBlock = 10, Blocks = 1 },
   new Spec { Version = 2, Size = 25, DataCodewords = 28, EcPerBlock = 16, Blocks = 1 },
   new Spec { Version = 3, Size = 29, DataCodewords = 44, EcPerBlock = 26, Blocks = 1 },
   new Spec { Version = 4, Size = 33, DataCodewords = 64, EcPerBlock = 18, Blocks = 2 },
   new Spec { Version = 5, Size = 37, DataCodewords = 86, EcPerBlock = 24, Blocks = 2 },
   new Spec { Version = 6, Size = 41, DataCodewords = 108, EcPerBlock = 16, Blocks = 4 }
  };

  static bool IsAlphanumeric(string text) {
   if (string.IsNullOrEmpty(text)) return false;
   foreach (var c in text) {
    if (AlphaCharset.IndexOf(c) < 0) return false;
   }
   return true;
  }

  static void AppendBits(List<bool> bits, int val, int count) {
   for (int i = count - 1; i >= 0; i--) bits.Add(((val >> i) & 1) != 0);
  }

  static byte GfMul(int x, int y) {
   int r = 0;
   for (int i = 7; i >= 0; i--) {
    r = (r << 1) ^ ((r >> 7) * 0x11D);
    if (((y >> i) & 1) != 0) r ^= x;
   }
   return (byte)r;
  }

  static byte[] ReedSolomonDivisor(int degree) {
   var result = new byte[degree];
   result[degree - 1] = 1;
   int root = 1;
   for (int i = 0; i < degree; i++) {
    for (int j = 0; j < degree; j++) {
     result[j] = GfMul(result[j], root);
     if (j + 1 < degree) result[j] ^= result[j + 1];
    }
    root = GfMul(root, 0x02);
   }
   return result;
  }

  static byte[] ReedSolomonRemainder(byte[] data, int offset, int len, byte[] divisor) {
   int degree = divisor.Length;
   var rem = new byte[degree];
   for (int i = 0; i < len; i++) {
    byte factor = (byte)(data[offset + i] ^ rem[0]);
    Buffer.BlockCopy(rem, 1, rem, 0, degree - 1);
    rem[degree - 1] = 0;
    for (int j = 0; j < degree; j++) rem[j] ^= GfMul(divisor[j], factor);
   }
   return rem;
  }

  internal static bool[,] Encode(string text) {
   if (string.IsNullOrEmpty(text)) throw new ArgumentException("Empty QR payload");
   bool alpha = IsAlphanumeric(text);
   byte[] utf8 = alpha ? null : Encoding.UTF8.GetBytes(text);

   var bits = new List<bool>();
   if (alpha) {
    AppendBits(bits, 0x2, 4); // Alphanumeric mode
    AppendBits(bits, text.Length, 9);
    for (int i = 0; i + 1 < text.Length; i += 2) {
     int v = AlphaCharset.IndexOf(text[i]) * 45 + AlphaCharset.IndexOf(text[i + 1]);
     AppendBits(bits, v, 11);
    }
    if ((text.Length & 1) == 1) AppendBits(bits, AlphaCharset.IndexOf(text[text.Length - 1]), 6);
   } else {
    AppendBits(bits, 0x4, 4); // Byte mode
    AppendBits(bits, utf8.Length, 8);
    foreach (var b in utf8) AppendBits(bits, b, 8);
   }

   Spec spec = default;
   bool found = false;
   foreach (var s in SpecsM) {
    if (bits.Count <= s.DataCodewords * 8) { spec = s; found = true; break; }
   }
   if (!found) throw new ArgumentException("QR payload too long");

   int capBits = spec.DataCodewords * 8;
   AppendBits(bits, 0, Math.Min(4, capBits - bits.Count));
   while ((bits.Count & 7) != 0) bits.Add(false);
   for (int pad = 0; bits.Count < capBits; pad ^= 1) AppendBits(bits, pad == 0 ? 0xEC : 0x11, 8);

   var dataBytes = new byte[spec.DataCodewords];
   for (int i = 0; i < bits.Count; i++) {
    if (bits[i]) dataBytes[i >> 3] |= (byte)(1 << (7 - (i & 7)));
   }

   int blockDataLen = spec.DataCodewords / spec.Blocks;
   var divisor = ReedSolomonDivisor(spec.EcPerBlock);
   var blocksEc = new byte[spec.Blocks][];
   for (int b = 0; b < spec.Blocks; b++) {
    blocksEc[b] = ReedSolomonRemainder(dataBytes, b * blockDataLen, blockDataLen, divisor);
   }

   var allCodewords = new List<byte>(spec.DataCodewords + spec.Blocks * spec.EcPerBlock);
   for (int i = 0; i < blockDataLen; i++) {
    for (int b = 0; b < spec.Blocks; b++) allCodewords.Add(dataBytes[b * blockDataLen + i]);
   }
   for (int i = 0; i < spec.EcPerBlock; i++) {
    for (int b = 0; b < spec.Blocks; b++) allCodewords.Add(blocksEc[b][i]);
   }

   int n = spec.Size;
   var modules = new bool[n, n];
   var isFunc = new bool[n, n];

   void SetFunc(int r, int c, bool black) {
    modules[r, c] = black;
    isFunc[r, c] = true;
   }

   void DrawFinder(int topR, int topC) {
    for (int dy = -1; dy <= 7; dy++) {
     for (int dx = -1; dx <= 7; dx++) {
      int r = topR + dy, c = topC + dx;
      if (r < 0 || r >= n || c < 0 || c >= n) continue;
      int dist = Math.Max(Math.Abs(dy - 3), Math.Abs(dx - 3));
      SetFunc(r, c, dist != 2 && dist != 4);
     }
    }
   }

   DrawFinder(0, 0);
   DrawFinder(0, n - 7);
   DrawFinder(n - 7, 0);

   for (int i = 8; i < n - 8; i++) {
    SetFunc(6, i, (i & 1) == 0);
    SetFunc(i, 6, (i & 1) == 0);
   }

   if (spec.Version >= 2) {
    int ac = n - 7;
    for (int dy = -2; dy <= 2; dy++) {
     for (int dx = -2; dx <= 2; dx++) {
      SetFunc(ac + dy, ac + dx, Math.Max(Math.Abs(dy), Math.Abs(dx)) != 1);
     }
    }
   }

   SetFunc(n - 8, 8, true); // Dark module

   // Reserve format info cells before placing data
   for (int i = 0; i <= 8; i++) {
    if (!isFunc[8, i]) SetFunc(8, i, false);
    if (!isFunc[i, 8]) SetFunc(i, 8, false);
   }
   for (int i = 0; i < 8; i++) {
    if (!isFunc[8, n - 1 - i]) SetFunc(8, n - 1 - i, false);
    if (i < 7 && !isFunc[n - 1 - i, 8]) SetFunc(n - 1 - i, 8, false);
   }

   // Place data bits in zig-zag columns
   int bitIdx = 0, totalDataBits = allCodewords.Count * 8;
   for (int right = n - 1; right >= 1; right -= 2) {
    if (right == 6) right = 5;
    for (int vert = 0; vert < n; vert++) {
     for (int j = 0; j < 2; j++) {
      int x = right - j;
      bool upward = ((right + 1) & 2) == 0;
      int y = upward ? (n - 1 - vert) : vert;
      if (!isFunc[y, x] && bitIdx < totalDataBits) {
       bool bit = ((allCodewords[bitIdx >> 3] >> (7 - (bitIdx & 7))) & 1) != 0;
       modules[y, x] = bit;
       bitIdx++;
      }
     }
    }
   }

   // Evaluate all 8 masks and pick lowest penalty
   int bestMask = 0, bestPenalty = int.MaxValue;
   for (int mask = 0; mask < 8; mask++) {
    var cand = (bool[,])modules.Clone();
    ApplyMask(cand, isFunc, n, mask);
    WriteFormatBits(cand, n, mask);
    int p = PenaltyScore(cand, n);
    if (p < bestPenalty) { bestPenalty = p; bestMask = mask; }
   }

   ApplyMask(modules, isFunc, n, bestMask);
   WriteFormatBits(modules, n, bestMask);
   return modules;
  }

  static void ApplyMask(bool[,] m, bool[,] isFunc, int n, int mask) {
   for (int r = 0; r < n; r++) {
    for (int c = 0; c < n; c++) {
     if (isFunc[r, c]) continue;
     bool invert = false;
     switch (mask) {
      case 0: invert = ((r + c) & 1) == 0; break;
      case 1: invert = (r & 1) == 0; break;
      case 2: invert = (c % 3) == 0; break;
      case 3: invert = ((r + c) % 3) == 0; break;
      case 4: invert = (((r / 2) + (c / 3)) & 1) == 0; break;
      case 5: invert = ((r * c) % 2 + (r * c) % 3) == 0; break;
      case 6: invert = ((((r * c) % 2) + ((r * c) % 3)) & 1) == 0; break;
      case 7: invert = ((((r + c) % 2) + ((r * c) % 3)) & 1) == 0; break;
     }
     if (invert) m[r, c] = !m[r, c];
    }
   }
  }

  static void WriteFormatBits(bool[,] m, int n, int mask) {
   int data = mask; // ECC level M = 00
   int rem = data;
   for (int i = 0; i < 10; i++) rem = (rem << 1) ^ ((rem >> 9) * 0x537);
   int bits = ((data << 10) | rem) ^ 0x5412;
   // ISO/IEC 18004: bit 14 (MSB) at (8,0)/(n-1,8) down to bit 0 (LSB) at (0,8)/(8,n-1)
   for (int i = 0; i <= 5; i++) m[8, i] = ((bits >> (14 - i)) & 1) != 0;
   m[8, 7] = ((bits >> 8) & 1) != 0;
   m[8, 8] = ((bits >> 7) & 1) != 0;
   m[7, 8] = ((bits >> 6) & 1) != 0;
   for (int i = 5; i >= 0; i--) m[i, 8] = ((bits >> i) & 1) != 0;

   for (int i = 0; i < 7; i++) m[n - 1 - i, 8] = ((bits >> (14 - i)) & 1) != 0;
   for (int i = 0; i < 8; i++) m[8, n - 8 + i] = ((bits >> (7 - i)) & 1) != 0;
  }

  static int PenaltyScore(bool[,] m, int n) {
   int score = 0;
   for (int r = 0; r < n; r++) {
    int run = 1;
    for (int c = 1; c < n; c++) {
     if (m[r, c] == m[r, c - 1]) { run++; if (run == 5) score += 3; else if (run > 5) score++; }
     else run = 1;
    }
    int crun = 1;
    for (int c = 1; c < n; c++) {
     if (m[c, r] == m[c - 1, r]) { crun++; if (crun == 5) score += 3; else if (crun > 5) score++; }
     else crun = 1;
    }
   }
   for (int r = 0; r < n - 1; r++) {
    for (int c = 0; c < n - 1; c++) {
     bool b = m[r, c];
     if (m[r, c + 1] == b && m[r + 1, c] == b && m[r + 1, c + 1] == b) score += 3;
    }
   }
   int dark = 0;
   for (int r = 0; r < n; r++) for (int c = 0; c < n; c++) if (m[r, c]) dark++;
   int total = n * n;
   int k = Math.Abs(dark * 20 - total * 10) / total;
   score += k * 10;
   return score;
  }

  internal static BitmapSource RenderBitmap(string text, int scale = 6) {
   var mod = Encode(text);
   int n = mod.GetLength(0);
   int pxSize = n * scale;
   var pixels = new byte[pxSize * pxSize];
   for (int r = 0; r < n; r++) {
    for (int c = 0; c < n; c++) {
     byte val = mod[r, c] ? (byte)0x0B : (byte)0xFF;
     for (int sy = 0; sy < scale; sy++) {
      int rowOffset = (r * scale + sy) * pxSize + c * scale;
      for (int sx = 0; sx < scale; sx++) pixels[rowOffset + sx] = val;
     }
    }
   }
   var bmp = BitmapSource.Create(pxSize, pxSize, 96, 96, PixelFormats.Gray8, null, pixels, pxSize);
   bmp.Freeze();
   return bmp;
  }
 }
}
