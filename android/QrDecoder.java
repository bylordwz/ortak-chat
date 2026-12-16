package app.ortakchat.mobile;
import java.nio.charset.StandardCharsets;
import java.util.*;

public final class QrDecoder {
    private static final String ALPHA = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:";
    private static final int[] FORMAT_INFO_DECODE = {
        0x5412, 0x00, 0x5125, 0x01, 0x5E7C, 0x02, 0x5B4B, 0x03,
        0x45F9, 0x04, 0x40CE, 0x05, 0x4F97, 0x06, 0x4AA0, 0x07,
        0x77C4, 0x08, 0x72F3, 0x09, 0x7DAA, 0x0A, 0x789D, 0x0B,
        0x662F, 0x0C, 0x6318, 0x0D, 0x6C41, 0x0E, 0x6976, 0x0F,
        0x1689, 0x10, 0x13BE, 0x11, 0x1CE7, 0x12, 0x19D0, 0x13,
        0x0762, 0x14, 0x0255, 0x15, 0x0D0C, 0x16, 0x083B, 0x17,
        0x355F, 0x18, 0x3068, 0x19, 0x3F31, 0x1A, 0x3A06, 0x1B,
        0x24B4, 0x1C, 0x2183, 0x1D, 0x2EDA, 0x1E, 0x2BED, 0x1F
    };

    // [version 1..6][ecBits 0=M, 1=L, 2=H, 3=Q] -> {totalCodewords, ecPerBlock, blocksG1, dataG1, blocksG2, dataG2}
    private static final int[][][] VERSION_SPECS = {
        {{26,10,1,16,0,0}, {26,7,1,19,0,0}, {26,17,1,9,0,0}, {26,13,1,13,0,0}},
        {{44,16,1,28,0,0}, {44,10,1,34,0,0}, {44,28,1,16,0,0}, {44,22,1,22,0,0}},
        {{70,26,1,44,0,0}, {70,15,1,55,0,0}, {70,22,2,13,0,0}, {70,18,2,17,0,0}},
        {{100,18,2,32,0,0}, {100,20,1,80,0,0}, {100,16,4,9,0,0}, {100,26,2,24,0,0}},
        {{134,24,2,43,0,0}, {134,26,1,108,0,0}, {134,22,2,11,2,12}, {134,18,2,15,2,16}},
        {{172,16,4,27,0,0}, {172,18,2,68,0,0}, {172,28,4,15,0,0}, {172,24,4,19,0,0}}
    };

    private static final int[] GF_EXP = new int[256];
    private static final int[] GF_LOG = new int[256];
    static {
        int x = 1;
        for (int i = 0; i < 256; i++) {
            GF_EXP[i] = x;
            GF_LOG[x] = i;
            x <<= 1;
            if (x >= 256) x ^= 0x11D;
        }
        GF_LOG[0] = 0;
    }

    private static int gfMul(int a, int b) {
        if (a == 0 || b == 0) return 0;
        return GF_EXP[(GF_LOG[a] + GF_LOG[b]) % 255];
    }

    private static int gfInv(int a) {
        if (a == 0) throw new ArithmeticException();
        return GF_EXP[255 - GF_LOG[a]];
    }

    public static String decodeYPlane(byte[] yData, int width, int height, int rowStride) {
        if (yData == null || width < 40 || height < 40) return null;
        byte[] luma = new byte[width * height];
        if (rowStride == width && yData.length >= width * height) {
            System.arraycopy(yData, 0, luma, 0, width * height);
        } else {
            for (int r = 0; r < height; r++) {
                int srcOff = r * rowStride;
                if (srcOff + width > yData.length) break;
                System.arraycopy(yData, srcOff, luma, r * width, width);
            }
        }
        return decodeLuma(luma, width, height);
    }

    public static String decodeLuma(byte[] luma, int w, int h) {
        if (luma == null || luma.length < w * h || w < 40 || h < 40) return null;
        boolean[] bin = binarizeAdaptive(luma, w, h);
        List<Finder> centers = findFinderPatterns(bin, w, h);
        if (centers.size() < 3) return null;

        int limit = Math.min(centers.size(), 8);
        for (int i = 0; i < limit; i++) {
            for (int j = i + 1; j < limit; j++) {
                for (int k = j + 1; k < limit; k++) {
                    Finder[] ordered = orderFinders(centers.get(i), centers.get(j), centers.get(k));
                    if (ordered == null) continue;
                    String res = tryDecodeWithFinders(bin, w, h, ordered[0], ordered[1], ordered[2]);
                    if (res != null) return res;
                }
            }
        }
        return null;
    }

    private static boolean[] binarizeAdaptive(byte[] luma, int w, int h) {
        int gMin = 255, gMax = 0;
        for (int i = 0; i < w * h; i += 4) {
            int p = luma[i] & 0xFF;
            if (p < gMin) gMin = p;
            if (p > gMax) gMax = p;
        }
        int gMid = (gMin + gMax) >> 1;

        int bw = Math.max(1, w >> 3);
        int bh = Math.max(1, h >> 3);
        int[] blackPoints = new int[bw * bh];
        for (int by = 0; by < bh; by++) {
            int y0 = by << 3;
            int yMax = Math.min(h - 8, y0);
            for (int bx = 0; bx < bw; bx++) {
                int x0 = bx << 3;
                int xMax = Math.min(w - 8, x0);
                int sum = 0, min = 255, max = 0;
                for (int yy = 0; yy < 8; yy++) {
                    int off = (yMax + yy) * w + xMax;
                    for (int xx = 0; xx < 8; xx++) {
                        int p = luma[off + xx] & 0xFF;
                        sum += p;
                        if (p < min) min = p;
                        if (p > max) max = p;
                    }
                }
                int avg = (min + max) >> 1;
                if (max - min <= 24) {
                    if (avg < gMid - 15) {
                        avg = Math.min(255, max + 14);
                    } else {
                        avg = min >> 1;
                        if (by > 0 && bx > 0) {
                            int nb = (blackPoints[(by - 1) * bw + bx] + 2 * blackPoints[by * bw + (bx - 1)] + blackPoints[(by - 1) * bw + (bx - 1)]) >> 2;
                            if (min < nb) avg = nb;
                        }
                    }
                }
                blackPoints[by * bw + bx] = avg;
            }
        }

        boolean[] bin = new boolean[w * h];
        for (int by = 0; by < bh; by++) {
            int cy = Math.max(2, Math.min(bh - 3, by));
            int y0 = by << 3;
            int yEnd = (by == bh - 1) ? h : (y0 + 8);
            for (int bx = 0; bx < bw; bx++) {
                int cx = Math.max(2, Math.min(bw - 3, bx));
                int sum = 0;
                for (int z = -2; z <= 2; z++) {
                    int row = (cy + z) * bw;
                    sum += blackPoints[row + cx - 2] + blackPoints[row + cx - 1] + blackPoints[row + cx] + blackPoints[row + cx + 1] + blackPoints[row + cx + 2];
                }
                int thr = sum / 25;
                int x0 = bx << 3;
                int xEnd = (bx == bw - 1) ? w : (x0 + 8);
                for (int yy = y0; yy < yEnd; yy++) {
                    int off = yy * w;
                    for (int xx = x0; xx < xEnd; xx++) {
                        bin[off + xx] = (luma[off + xx] & 0xFF) <= thr;
                    }
                }
            }
        }
        return bin;
    }

    private static final class Finder {
        float x, y, mod;
        int count;
        Finder(float x, float y, float mod) { this.x = x; this.y = y; this.mod = mod; this.count = 1; }
    }

    private static boolean foundRatio(int[] sc) {
        int total = sc[0] + sc[1] + sc[2] + sc[3] + sc[4];
        if (total < 7) return false;
        float mod = total / 7.0f;
        float maxVar = mod * 0.52f;
        return Math.abs(mod - sc[0]) < maxVar
            && Math.abs(mod - sc[1]) < maxVar
            && Math.abs(3.0f * mod - sc[2]) < 3.0f * maxVar
            && Math.abs(mod - sc[3]) < maxVar
            && Math.abs(mod - sc[4]) < maxVar;
    }

    private static float centerFromEnd(int[] sc, int end) {
        return (end - sc[4] - sc[3]) - sc[2] / 2.0f;
    }

    private static float crossCheckVertical(boolean[] bin, int w, int h, int startI, int centerJ, int maxCount, int origTotal) {
        int[] sc = new int[5];
        int i = startI;
        while (i >= 0 && bin[i * w + centerJ]) { sc[2]++; i--; }
        if (i < 0) return Float.NaN;
        while (i >= 0 && !bin[i * w + centerJ] && sc[1] <= maxCount) { sc[1]++; i--; }
        if (i < 0 || sc[1] > maxCount) return Float.NaN;
        while (i >= 0 && bin[i * w + centerJ] && sc[0] <= maxCount) { sc[0]++; i--; }
        if (sc[0] > maxCount) return Float.NaN;

        i = startI + 1;
        while (i < h && bin[i * w + centerJ]) { sc[2]++; i++; }
        if (i == h) return Float.NaN;
        while (i < h && !bin[i * w + centerJ] && sc[3] < maxCount) { sc[3]++; i++; }
        if (i == h || sc[3] >= maxCount) return Float.NaN;
        while (i < h && bin[i * w + centerJ] && sc[4] < maxCount) { sc[4]++; i++; }
        if (sc[4] >= maxCount) return Float.NaN;

        int total = sc[0] + sc[1] + sc[2] + sc[3] + sc[4];
        if (5 * Math.abs(total - origTotal) >= 2 * origTotal) return Float.NaN;
        return foundRatio(sc) ? centerFromEnd(sc, i) : Float.NaN;
    }

    private static float crossCheckHorizontal(boolean[] bin, int w, int h, int startJ, int centerI, int maxCount, int origTotal) {
        int[] sc = new int[5];
        int off = centerI * w;
        int j = startJ;
        while (j >= 0 && bin[off + j]) { sc[2]++; j--; }
        if (j < 0) return Float.NaN;
        while (j >= 0 && !bin[off + j] && sc[1] <= maxCount) { sc[1]++; j--; }
        if (j < 0 || sc[1] > maxCount) return Float.NaN;
        while (j >= 0 && bin[off + j] && sc[0] <= maxCount) { sc[0]++; j--; }
        if (sc[0] > maxCount) return Float.NaN;

        j = startJ + 1;
        while (j < w && bin[off + j]) { sc[2]++; j++; }
        if (j == w) return Float.NaN;
        while (j < w && !bin[off + j] && sc[3] < maxCount) { sc[3]++; j++; }
        if (j == w || sc[3] >= maxCount) return Float.NaN;
        while (j < w && bin[off + j] && sc[4] < maxCount) { sc[4]++; j++; }
        if (sc[4] >= maxCount) return Float.NaN;

        int total = sc[0] + sc[1] + sc[2] + sc[3] + sc[4];
        if (5 * Math.abs(total - origTotal) >= origTotal) return Float.NaN;
        return foundRatio(sc) ? centerFromEnd(sc, j) : Float.NaN;
    }

    private static boolean crossCheckDiagonal(boolean[] bin, int w, int h, int ci, int cj) {
        int[] sc = new int[5];
        int k = 0;
        while (ci >= k && cj >= k && bin[(ci - k) * w + (cj - k)]) { sc[2]++; k++; }
        if (ci < k || cj < k) return false;
        while (ci >= k && cj >= k && !bin[(ci - k) * w + (cj - k)]) { sc[1]++; k++; }
        if (ci < k || cj < k) return false;
        while (ci >= k && cj >= k && bin[(ci - k) * w + (cj - k)]) { sc[0]++; k++; }
        k = 1;
        while (ci + k < h && cj + k < w && bin[(ci + k) * w + (cj + k)]) { sc[2]++; k++; }
        if (ci + k >= h || cj + k >= w) return false;
        while (ci + k < h && cj + k < w && !bin[(ci + k) * w + (cj + k)]) { sc[3]++; k++; }
        if (ci + k >= h || cj + k >= w) return false;
        while (ci + k < h && cj + k < w && bin[(ci + k) * w + (cj + k)]) { sc[4]++; k++; }
        return foundRatio(sc);
    }

    private static List<Finder> findFinderPatterns(boolean[] bin, int w, int h) {
        List<Finder> list = new ArrayList<>();
        int iSkip = Math.max(1, (3 * h) / (4 * 97));
        int[] sc = new int[5];
        for (int i = iSkip - 1; i < h; i += iSkip) {
            Arrays.fill(sc, 0);
            int cur = 0;
            int off = i * w;
            for (int j = 0; j < w; j++) {
                if (bin[off + j]) {
                    if ((cur & 1) == 1) cur++;
                    sc[cur]++;
                } else {
                    if ((cur & 1) == 0) {
                        if (cur == 4) {
                            if (foundRatio(sc)) {
                                maybeAddFinder(list, bin, w, h, sc, i, j);
                                cur = 0;
                                Arrays.fill(sc, 0);
                            } else {
                                sc[0] = sc[2]; sc[1] = sc[3]; sc[2] = sc[4]; sc[3] = 1; sc[4] = 0; cur = 3;
                            }
                        } else {
                            sc[++cur]++;
                        }
                    } else {
                        sc[cur]++;
                    }
                }
            }
            if (foundRatio(sc)) maybeAddFinder(list, bin, w, h, sc, i, w);
        }
        Collections.sort(list, (a, b) -> Integer.compare(b.count, a.count));
        return list;
    }

    private static void maybeAddFinder(List<Finder> list, boolean[] bin, int w, int h, int[] sc, int i, int j) {
        int total = sc[0] + sc[1] + sc[2] + sc[3] + sc[4];
        float cx = centerFromEnd(sc, j);
        float cy = crossCheckVertical(bin, w, h, i, (int) cx, sc[2], total);
        if (Float.isNaN(cy)) return;
        float cx2 = crossCheckHorizontal(bin, w, h, (int) cx, (int) cy, sc[2], total);
        if (Float.isNaN(cx2)) return;
        if (!crossCheckDiagonal(bin, w, h, (int) cy, (int) cx2)) return;
        float mod = total / 7.0f;
        for (Finder f : list) {
            if (Math.abs(f.x - cx2) <= mod && Math.abs(f.y - cy) <= mod && Math.abs(f.mod - mod) <= Math.max(1.0f, f.mod)) {
                int c = f.count;
                f.x = (c * f.x + cx2) / (c + 1);
                f.y = (c * f.y + cy) / (c + 1);
                f.mod = (c * f.mod + mod) / (c + 1);
                f.count = c + 1;
                return;
            }
        }
        list.add(new Finder(cx2, cy, mod));
    }

    private static float dist(float x1, float y1, float x2, float y2) {
        float dx = x1 - x2, dy = y1 - y2;
        return (float) Math.sqrt(dx * dx + dy * dy);
    }

    private static Finder[] orderFinders(Finder a, Finder b, Finder c) {
        float dAB = dist(a.x, a.y, b.x, b.y);
        float dAC = dist(a.x, a.y, c.x, c.y);
        float dBC = dist(b.x, b.y, c.x, c.y);
        Finder pA, pB, pC;
        if (dBC >= dAB && dBC >= dAC) { pB = a; pA = b; pC = c; }
        else if (dAC >= dBC && dAC >= dAB) { pB = b; pA = a; pC = c; }
        else { pB = c; pA = a; pC = b; }

        float d1 = dist(pB.x, pB.y, pA.x, pA.y);
        float d2 = dist(pB.x, pB.y, pC.x, pC.y);
        float hyp = dist(pA.x, pA.y, pC.x, pC.y);
        if (d1 < 10f || d2 < 10f) return null;
        if (Math.abs(d1 - d2) > 0.35f * Math.max(d1, d2)) return null;
        float expectedHyp = (float) Math.sqrt(d1 * d1 + d2 * d2);
        if (Math.abs(hyp - expectedHyp) > 0.28f * expectedHyp) return null;

        float cross = (pC.x - pB.x) * (pA.y - pB.y) - (pC.y - pB.y) * (pA.x - pB.x);
        if (cross < 0) { Finder tmp = pA; pA = pC; pC = tmp; }
        return new Finder[]{pA, pB, pC}; // bottomLeft, topLeft, topRight
    }

    private static String tryDecodeWithFinders(boolean[] bin, int w, int h, Finder bl, Finder tl, Finder tr) {
        float mod = (tl.mod + tr.mod + bl.mod) / 3.0f;
        if (mod < 1.0f) return null;
        int rawDim = Math.round(((dist(tl.x, tl.y, tr.x, tr.y) / mod) + (dist(tl.x, tl.y, bl.x, bl.y) / mod)) / 2.0f) + 7;
        int rem = rawDim & 3;
        if (rem == 0) rawDim++;
        else if (rem == 2) rawDim--;
        else if (rem == 3) rawDim -= 2;
        if (rawDim < 21 || rawDim > 41) return null;

        int[] tryDims = { rawDim, rawDim - 4, rawDim + 4 };
        for (int dim : tryDims) {
            if (dim < 21 || dim > 41) continue;
            float[] align = dim >= 25 ? findAlignment(bin, w, h, tl, tr, bl, dim, mod) : null;
            float[] H = computeHomography(dim, tl, tr, bl, align);
            if (H != null) {
                String res = sampleAndDecode(bin, w, h, dim, H);
                if (res != null) return res;
            }
            if (align != null) {
                float[] Haff = computeHomography(dim, tl, tr, bl, null);
                if (Haff != null) {
                    String res = sampleAndDecode(bin, w, h, dim, Haff);
                    if (res != null) return res;
                }
            }
        }
        return null;
    }

    private static float[] findAlignment(boolean[] bin, int w, int h, Finder tl, Finder tr, Finder bl, int dim, float mod) {
        float u = (dim - 10.0f) / (dim - 7.0f);
        float px = tl.x + u * ((tr.x - tl.x) + (bl.x - tl.x));
        float py = tl.y + u * ((tr.y - tl.y) + (bl.y - tl.y));
        int rad = (int) Math.ceil(mod * 4.0f);
        int x0 = Math.max(0, (int) px - rad), x1 = Math.min(w - 1, (int) px + rad);
        int y0 = Math.max(0, (int) py - rad), y1 = Math.min(h - 1, (int) py + rad);
        int minMod = Math.max(1, (int) (mod * 0.45f)), maxMod = Math.max(2, (int) Math.ceil(mod * 1.8f));

        int[] sc = new int[3];
        for (int iDelta = 0; iDelta <= rad; iDelta++) {
            int row = (int) py + ((iDelta & 1) == 0 ? (iDelta >> 1) : -((iDelta + 1) >> 1));
            if (row < y0 || row > y1) continue;
            Arrays.fill(sc, 0);
            int cur = 0, off = row * w;
            for (int col = x0; col <= x1; col++) {
                boolean dark = bin[off + col];
                if (dark) {
                    if (cur == 1) sc[1]++;
                    else if (cur == 0) { sc[1] = 1; sc[2] = 0; cur = 1; }
                    else {
                        if (alignRatio(sc, mod)) {
                            float cx = (col - sc[2]) - sc[1] / 2.0f;
                            float cy = crossCheckAlignV(bin, w, h, row, (int) cx, sc[1], sc[0] + sc[1] + sc[2], mod);
                            if (!Float.isNaN(cy)) return new float[]{cx, cy};
                        }
                        sc[0] = sc[2]; sc[1] = 1; sc[2] = 0; cur = 1;
                    }
                } else {
                    if (cur == 1) { cur = 2; sc[2]++; }
                    else if (cur == 2) sc[2]++;
                    else sc[0]++;
                }
            }
        }
        return null;
    }

    private static boolean alignRatio(int[] sc, float mod) {
        if (sc[0] == 0 || sc[1] == 0 || sc[2] == 0) return false;
        int total = sc[0] + sc[1] + sc[2];
        float m = total / 3.0f;
        return Math.abs(m - mod) <= mod * 0.55f
            && Math.abs(sc[0] - m) <= m * 0.6f
            && Math.abs(sc[1] - m) <= m * 0.6f
            && Math.abs(sc[2] - m) <= m * 0.6f;
    }

    private static float crossCheckAlignV(boolean[] bin, int w, int h, int startI, int cx, int maxCount, int origTotal, float mod) {
        int[] sc = new int[3];
        int i = startI;
        while (i >= 0 && bin[i * w + cx] && sc[1] <= maxCount * 2) { sc[1]++; i--; }
        if (i < 0 || sc[1] > maxCount * 2) return Float.NaN;
        while (i >= 0 && !bin[i * w + cx] && sc[0] <= maxCount * 2) { sc[0]++; i--; }
        if (sc[0] > maxCount * 2) return Float.NaN;
        int j = startI + 1;
        while (j < h && bin[j * w + cx] && sc[1] <= maxCount * 2) { sc[1]++; j++; }
        if (j == h || sc[1] > maxCount * 2) return Float.NaN;
        while (j < h && !bin[j * w + cx] && sc[2] <= maxCount * 2) { sc[2]++; j++; }
        if (sc[2] > maxCount * 2) return Float.NaN;
        int total = sc[0] + sc[1] + sc[2];
        if (5 * Math.abs(total - origTotal) >= 2 * origTotal) return Float.NaN;
        return alignRatio(sc, mod) ? (j - sc[2]) - sc[1] / 2.0f : Float.NaN;
    }

    private static float[] squareToQuad(float x0, float y0, float x1, float y1, float x2, float y2, float x3, float y3) {
        float dx3 = x0 - x1 + x2 - x3;
        float dy3 = y0 - y1 + y2 - y3;
        if (Math.abs(dx3) < 1e-6f && Math.abs(dy3) < 1e-6f) {
            return new float[]{
                x1 - x0, y1 - y0, 0,
                x2 - x1, y2 - y1, 0,
                x0,      y0,      1
            };
        }
        float dx1 = x1 - x2, dx2 = x3 - x2;
        float dy1 = y1 - y2, dy2 = y3 - y2;
        float denom = dx1 * dy2 - dx2 * dy1;
        if (Math.abs(denom) < 1e-6f) return null;
        float a13 = (dx3 * dy2 - dx2 * dy3) / denom;
        float a23 = (dx1 * dy3 - dx3 * dy1) / denom;
        return new float[]{
            x1 - x0 + a13 * x1, y1 - y0 + a13 * y1, a13,
            x3 - x0 + a23 * x3, y3 - y0 + a23 * y3, a23,
            x0,                 y0,                 1
        };
    }

    private static float[] invert3x3(float[] m) {
        float a = m[0], b = m[1], c = m[2];
        float d = m[3], e = m[4], f = m[5];
        float g = m[6], h = m[7], i = m[8];
        float A = e * i - f * h, B = -(d * i - f * g), C = d * h - e * g;
        float D = -(b * i - c * h), E = a * i - c * g, F = -(a * h - b * g);
        float G = b * f - c * e, H = -(a * f - c * d), I = a * e - b * d;
        float det = a * A + b * B + c * C;
        if (Math.abs(det) < 1e-6f) return null;
        float inv = 1.0f / det;
        return new float[]{ A*inv, D*inv, G*inv, B*inv, E*inv, H*inv, C*inv, F*inv, I*inv };
    }

    private static float[] mul3x3(float[] a, float[] b) {
        return new float[]{
            a[0]*b[0]+a[1]*b[3]+a[2]*b[6], a[0]*b[1]+a[1]*b[4]+a[2]*b[7], a[0]*b[2]+a[1]*b[5]+a[2]*b[8],
            a[3]*b[0]+a[4]*b[3]+a[5]*b[6], a[3]*b[1]+a[4]*b[4]+a[5]*b[7], a[3]*b[2]+a[4]*b[5]+a[5]*b[8],
            a[6]*b[0]+a[7]*b[3]+a[8]*b[6], a[6]*b[1]+a[7]*b[4]+a[8]*b[7], a[6]*b[2]+a[7]*b[5]+a[8]*b[8]
        };
    }

    private static float[] computeHomography(int dim, Finder tl, Finder tr, Finder bl, float[] align) {
        float srcX3 = align != null ? dim - 6.5f : dim - 3.5f;
        float srcY3 = align != null ? dim - 6.5f : dim - 3.5f;
        float dstX3 = align != null ? align[0] : (tr.x - tl.x + bl.x);
        float dstY3 = align != null ? align[1] : (tr.y - tl.y + bl.y);
        float[] srcToUnit = invert3x3(squareToQuad(3.5f, 3.5f, dim - 3.5f, 3.5f, srcX3, srcY3, 3.5f, dim - 3.5f));
        if (srcToUnit == null) return null;
        float[] unitToDst = squareToQuad(tl.x, tl.y, tr.x, tr.y, dstX3, dstY3, bl.x, bl.y);
        if (unitToDst == null) return null;
        return mul3x3(srcToUnit, unitToDst);
    }

    private static boolean sampleBit(boolean[] bin, int w, int h, float[] H, int gx, int gy) {
        float u = gx + 0.5f, v = gy + 0.5f;
        float denom = u * H[2] + v * H[5] + H[8];
        if (Math.abs(denom) < 1e-6f) return false;
        int x = Math.round((u * H[0] + v * H[3] + H[6]) / denom);
        int y = Math.round((u * H[1] + v * H[4] + H[7]) / denom);
        if (x < 0 || x >= w || y < 0 || y >= h) return false;
        return bin[y * w + x];
    }

    private static int decodeFormatBits(int f1, int f2) {
        int bestDist = 4, bestInfo = -1;
        for (int i = 0; i < FORMAT_INFO_DECODE.length; i += 2) {
            int target = FORMAT_INFO_DECODE[i];
            if (target == f1 || target == f2) return FORMAT_INFO_DECODE[i + 1];
            int d1 = Integer.bitCount(f1 ^ target);
            if (d1 < bestDist) { bestDist = d1; bestInfo = FORMAT_INFO_DECODE[i + 1]; }
            int d2 = Integer.bitCount(f2 ^ target);
            if (d2 < bestDist) { bestDist = d2; bestInfo = FORMAT_INFO_DECODE[i + 1]; }
        }
        return bestInfo;
    }

    private static boolean isMaskInverted(int mask, int r, int c) {
        switch (mask) {
            case 0: return ((r + c) & 1) == 0;
            case 1: return (r & 1) == 0;
            case 2: return (c % 3) == 0;
            case 3: return ((r + c) % 3) == 0;
            case 4: return (((r / 2) + (c / 3)) & 1) == 0;
            case 5: return ((r * c) % 2 + (r * c) % 3) == 0;
            case 6: return ((((r * c) % 2) + ((r * c) % 3)) & 1) == 0;
            case 7: return ((((r + c) % 2) + ((r * c) % 3)) & 1) == 0;
            default: return false;
        }
    }

    private static String sampleAndDecode(boolean[] bin, int w, int h, int dim, float[] H) {
        boolean[][] grid = new boolean[dim][dim];
        for (int r = 0; r < dim; r++) {
            for (int c = 0; c < dim; c++) grid[r][c] = sampleBit(bin, w, h, H, c, r);
        }

        int f1 = 0;
        for (int i = 0; i <= 5; i++) f1 = (f1 << 1) | (grid[8][i] ? 1 : 0);
        f1 = (f1 << 1) | (grid[8][7] ? 1 : 0);
        f1 = (f1 << 1) | (grid[8][8] ? 1 : 0);
        f1 = (f1 << 1) | (grid[7][8] ? 1 : 0);
        for (int i = 5; i >= 0; i--) f1 = (f1 << 1) | (grid[i][8] ? 1 : 0);

        int f2 = 0;
        for (int i = dim - 1; i >= dim - 7; i--) f2 = (f2 << 1) | (grid[i][8] ? 1 : 0);
        for (int i = dim - 8; i < dim; i++) f2 = (f2 << 1) | (grid[8][i] ? 1 : 0);

        int fmt = decodeFormatBits(f1, f2);
        if (fmt < 0) return null;
        int ecBits = (fmt >> 3) & 3;
        int mask = fmt & 7;

        int version = (dim - 17) / 4;
        if (version < 1 || version > 6) return null;
        int[] spec = VERSION_SPECS[version - 1][ecBits];
        int totalCw = spec[0], ecPerBlock = spec[1], b1 = spec[2], d1 = spec[3], b2 = spec[4], d2 = spec[5];

        boolean[][] func = new boolean[dim][dim];
        for (int r = 0; r < 9; r++) for (int c = 0; c < 9; c++) func[r][c] = true;
        for (int r = 0; r < 9; r++) for (int c = dim - 8; c < dim; c++) func[r][c] = true;
        for (int r = dim - 8; r < dim; r++) for (int c = 0; c < 9; c++) func[r][c] = true;
        for (int i = 8; i < dim - 8; i++) { func[6][i] = true; func[i][6] = true; }
        if (version >= 2) {
            int ac = dim - 7;
            for (int dr = -2; dr <= 2; dr++) for (int dc = -2; dc <= 2; dc++) func[ac + dr][ac + dc] = true;
        }

        byte[] raw = new byte[totalCw];
        int byteIdx = 0, bitBuf = 0, bitsRead = 0;
        boolean upward = true;
        for (int right = dim - 1; right > 0; right -= 2) {
            if (right == 6) right--;
            for (int step = 0; step < dim; step++) {
                int r = upward ? (dim - 1 - step) : step;
                for (int dx = 0; dx < 2; dx++) {
                    int c = right - dx;
                    if (!func[r][c]) {
                        boolean bit = grid[r][c] ^ isMaskInverted(mask, r, c);
                        bitBuf = (bitBuf << 1) | (bit ? 1 : 0);
                        bitsRead++;
                        if (bitsRead == 8) {
                            if (byteIdx < totalCw) raw[byteIdx++] = (byte) bitBuf;
                            bitsRead = 0; bitBuf = 0;
                        }
                    }
                }
            }
            upward = !upward;
        }
        if (byteIdx != totalCw) return null;

        int numBlocks = b1 + b2;
        int[][] blocks = new int[numBlocks][];
        int[] dataLens = new int[numBlocks];
        for (int i = 0; i < b1; i++) { dataLens[i] = d1; blocks[i] = new int[d1 + ecPerBlock]; }
        for (int i = 0; i < b2; i++) { dataLens[b1 + i] = d2; blocks[b1 + i] = new int[d2 + ecPerBlock]; }

        int pos = 0;
        int maxData = Math.max(d1, d2);
        for (int i = 0; i < d1; i++) for (int b = 0; b < numBlocks; b++) blocks[b][i] = raw[pos++] & 0xFF;
        if (b2 > 0) for (int b = b1; b < numBlocks; b++) blocks[b][d1] = raw[pos++] & 0xFF;
        for (int i = 0; i < ecPerBlock; i++) for (int b = 0; b < numBlocks; b++) blocks[b][dataLens[b] + i] = raw[pos++] & 0xFF;

        byte[] corrected = new byte[b1 * d1 + b2 * d2];
        int cPos = 0;
        for (int b = 0; b < numBlocks; b++) {
            if (!rsCorrect(blocks[b], ecPerBlock)) return null;
            for (int i = 0; i < dataLens[b]; i++) corrected[cPos++] = (byte) blocks[b][i];
        }
        return parsePayload(corrected);
    }

    private static boolean rsCorrect(int[] cw, int ecCount) {
        int n = cw.length;
        int[] synd = new int[ecCount];
        boolean hasErr = false;
        for (int i = 0; i < ecCount; i++) {
            int val = 0, root = GF_EXP[i];
            for (int c : cw) val = gfMul(val, root) ^ c;
            synd[i] = val;
            if (val != 0) hasErr = true;
        }
        if (!hasErr) return true;

        int[] rLast = new int[ecCount + 1], rCurr = new int[ecCount];
        rLast[ecCount] = 1;
        for (int i = 0; i < ecCount; i++) rCurr[i] = synd[i];
        int[] tLast = {0}, tCurr = {1};

        while (deg(rCurr) >= ecCount / 2) {
            int dCurr = deg(rCurr), dLast = deg(rLast);
            if (dCurr < 0) return false;
            int[] q = new int[dLast - dCurr + 1];
            int invLead = gfInv(rCurr[dCurr]);
            int[] rRem = Arrays.copyOf(rLast, rLast.length);
            for (int i = dLast; i >= dCurr; i--) {
                if (rRem[i] == 0) continue;
                int scale = gfMul(rRem[i], invLead);
                int shift = i - dCurr;
                q[shift] ^= scale;
                for (int j = 0; j <= dCurr; j++) rRem[j + shift] ^= gfMul(scale, rCurr[j]);
            }
            int[] tNext = addPoly(tLast, mulPoly(q, tCurr));
            rLast = rCurr; rCurr = trim(rRem);
            tLast = tCurr; tCurr = tNext;
        }
        if (tCurr.length == 0 || tCurr[0] == 0) return false;
        int invSigma0 = gfInv(tCurr[0]);
        for (int i = 0; i < tCurr.length; i++) tCurr[i] = gfMul(tCurr[i], invSigma0);
        for (int i = 0; i < rCurr.length; i++) rCurr[i] = gfMul(rCurr[i], invSigma0);

        int numErr = deg(tCurr);
        if (numErr <= 0) return false;
        int[] errPos = new int[numErr];
        int found = 0;
        for (int i = 1; i < 256 && found < numErr; i++) {
            if (evalPoly(tCurr, i) == 0) errPos[found++] = i;
        }
        if (found != numErr) return false;

        for (int i = 0; i < numErr; i++) {
            int xInv = errPos[i];
            int denom = 1;
            for (int j = 0; j < numErr; j++) {
                if (i != j) denom = gfMul(denom, 1 ^ gfMul(errPos[j], gfInv(xInv)));
            }
            int mag = gfMul(evalPoly(rCurr, xInv), gfInv(denom));
            int loc = n - 1 - GF_LOG[gfInv(xInv)];
            if (loc < 0 || loc >= n) return false;
            cw[loc] ^= mag;
        }
        return true;
    }

    private static int deg(int[] p) {
        for (int i = p.length - 1; i >= 0; i--) if (p[i] != 0) return i;
        return -1;
    }
    private static int[] trim(int[] p) {
        int d = deg(p);
        return d < 0 ? new int[]{0} : Arrays.copyOf(p, d + 1);
    }
    private static int[] addPoly(int[] a, int[] b) {
        int[] out = new int[Math.max(a.length, b.length)];
        for (int i = 0; i < a.length; i++) out[i] ^= a[i];
        for (int i = 0; i < b.length; i++) out[i] ^= b[i];
        return out;
    }
    private static int[] mulPoly(int[] a, int[] b) {
        int[] out = new int[a.length + b.length];
        for (int i = 0; i < a.length; i++)
            for (int j = 0; j < b.length; j++) out[i + j] ^= gfMul(a[i], b[j]);
        return trim(out);
    }
    private static int evalPoly(int[] p, int x) {
        int y = 0;
        for (int i = p.length - 1; i >= 0; i--) y = gfMul(y, x) ^ p[i];
        return y;
    }

    private static final class BitReader {
        private final byte[] bytes;
        private int bitPos;
        BitReader(byte[] b) { bytes = b; }
        int available() { return bytes.length * 8 - bitPos; }
        int read(int n) {
            if (n > available()) return -1;
            int v = 0;
            for (int i = 0; i < n; i++) {
                v = (v << 1) | ((bytes[bitPos >> 3] >> (7 - (bitPos & 7))) & 1);
                bitPos++;
            }
            return v;
        }
    }

    private static String parsePayload(byte[] data) {
        BitReader br = new BitReader(data);
        StringBuilder sb = new StringBuilder();
        while (br.available() >= 4) {
            int mode = br.read(4);
            if (mode == 0) break;
            if (mode == 7) {
                int first = br.read(8);
                if (first < 0) return null;
                if ((first & 0x80) != 0) br.read((first & 0x40) != 0 ? 16 : 8);
                continue;
            }
            if (mode == 1) {
                int count = br.read(10);
                if (count < 0) return null;
                while (count >= 3) {
                    int v = br.read(10); if (v < 0 || v >= 1000) return null;
                    sb.append((char)('0' + v / 100)).append((char)('0' + (v / 10) % 10)).append((char)('0' + v % 10));
                    count -= 3;
                }
                if (count == 2) {
                    int v = br.read(7); if (v < 0 || v >= 100) return null;
                    sb.append((char)('0' + v / 10)).append((char)('0' + v % 10));
                } else if (count == 1) {
                    int v = br.read(4); if (v < 0 || v >= 10) return null;
                    sb.append((char)('0' + v));
                }
            } else if (mode == 2) {
                int count = br.read(9);
                if (count < 0) return null;
                while (count >= 2) {
                    int v = br.read(11); if (v < 0 || v >= 2025) return null;
                    sb.append(ALPHA.charAt(v / 45)).append(ALPHA.charAt(v % 45));
                    count -= 2;
                }
                if (count == 1) {
                    int v = br.read(6); if (v < 0 || v >= 45) return null;
                    sb.append(ALPHA.charAt(v));
                }
            } else if (mode == 4) {
                int count = br.read(8);
                if (count < 0 || br.available() < count * 8) return null;
                byte[] buf = new byte[count];
                for (int i = 0; i < count; i++) buf[i] = (byte) br.read(8);
                sb.append(new String(buf, StandardCharsets.UTF_8));
            } else {
                return null;
            }
        }
        return sb.length() > 0 ? sb.toString() : null;
    }
}
