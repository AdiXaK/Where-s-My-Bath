// Canvas.cs - the software rasterizer every picture is drawn with (pure C#): a 32-bit RGBA
// pixel buffer with anti-aliased rectangles, rounded rectangles, circles, ellipses, polygons,
// lines, arcs, gradients, radial glows and alpha-blended blits.  Works the same in Unity (the
// host uploads the finished buffer to a Texture2D) and in the headless test harness.
using System;

namespace Swompi.Core
{
    public sealed class Canvas
    {
        public readonly int W;
        public readonly int H;
        public readonly byte[] Px; // RGBA, row 0 = top row

        public Canvas(int w, int h)
        {
            W = w;
            H = h;
            Px = new byte[w * h * 4];
        }

        public void Clear()
        {
            Array.Clear(Px, 0, Px.Length);
        }

        public void Fill(Rgba c)
        {
            byte r = ToByte(c.R), g = ToByte(c.G), b = ToByte(c.B), a = ToByte(c.A);
            byte[] p = Px;
            for (int i = 0; i < p.Length; i += 4)
            {
                p[i] = r; p[i + 1] = g; p[i + 2] = b; p[i + 3] = a;
            }
        }

        public void CopyFrom(Canvas src)
        {
            Buffer.BlockCopy(src.Px, 0, Px, 0, Px.Length);
        }

        public void SetOpaque(int x, int y, byte r, byte g, byte b)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return;
            int i = (y * W + x) * 4;
            byte[] p = Px;
            p[i] = r; p[i + 1] = g; p[i + 2] = b; p[i + 3] = 255;
        }

        public void Set(int x, int y, byte r, byte g, byte b, byte a)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return;
            int i = (y * W + x) * 4;
            byte[] p = Px;
            p[i] = r; p[i + 1] = g; p[i + 2] = b; p[i + 3] = a;
        }

        public static byte ToByte(float v01)
        {
            if (v01 <= 0f) return 0;
            if (v01 >= 1f) return 255;
            return (byte)(v01 * 255f + 0.5f);
        }

        /// <summary>Straight-alpha "source over" blend of colour c with extra coverage.</summary>
        public void Blend(int x, int y, Rgba c, float cov)
        {
            if (cov <= 0f || x < 0 || y < 0 || x >= W || y >= H) return;
            float a = c.A * cov;
            if (a <= 0f) return;
            if (a > 1f) a = 1f;
            byte[] p = Px;
            int i = (y * W + x) * 4;
            float da = p[i + 3] * (1f / 255f);
            if (da >= 0.999f)
            {
                float inv = 1f - a;
                p[i] = (byte)(c.R * 255f * a + p[i] * inv + 0.5f);
                p[i + 1] = (byte)(c.G * 255f * a + p[i + 1] * inv + 0.5f);
                p[i + 2] = (byte)(c.B * 255f * a + p[i + 2] * inv + 0.5f);
                p[i + 3] = 255;
                return;
            }
            float outA = a + da * (1f - a);
            if (outA < 0.0001f)
            {
                p[i] = 0; p[i + 1] = 0; p[i + 2] = 0; p[i + 3] = 0;
                return;
            }
            float srcR = c.R * 255f, srcG = c.G * 255f, srcB = c.B * 255f;
            float invA = 1f / outA;
            p[i] = (byte)((srcR * a + p[i] * da * (1f - a)) * invA + 0.5f);
            p[i + 1] = (byte)((srcG * a + p[i + 1] * da * (1f - a)) * invA + 0.5f);
            p[i + 2] = (byte)((srcB * a + p[i + 2] * da * (1f - a)) * invA + 0.5f);
            p[i + 3] = (byte)(outA * 255f + 0.5f);
        }

        int Bx0(float minX) { int v = (int)Math.Floor(minX); return v < 0 ? 0 : v; }
        int By0(float minY) { int v = (int)Math.Floor(minY); return v < 0 ? 0 : v; }
        int Bx1(float maxX) { int v = (int)Math.Ceiling(maxX); return v > W - 1 ? W - 1 : v; }
        int By1(float maxY) { int v = (int)Math.Ceiling(maxY); return v > H - 1 ? H - 1 : v; }

        /// <summary>Axis aligned rectangle filled with a vertical gradient (cTop at top, cBottom at bottom).</summary>
        public void FillRectGradient(float x0, float y0, float x1, float y1, Rgba cTop, Rgba cBottom)
        {
            int ix0 = Bx0(x0 - 1f), iy0 = By0(y0 - 1f), ix1 = Bx1(x1 + 1f), iy1 = By1(y1 + 1f);
            float h = y1 - y0;
            if (h < 0.001f) h = 0.001f;
            for (int y = iy0; y <= iy1; y++)
            {
                float py = y + 0.5f;
                float t = MathUtil.Clamp01((py - y0) / h);
                Rgba c = Rgba.Lerp(cTop, cBottom, t);
                for (int x = ix0; x <= ix1; x++)
                {
                    float px = x + 0.5f;
                    // signed distance to the rectangle: negative inside, positive outside
                    float sx = Math.Max(x0 - px, px - x1);
                    float sy = Math.Max(y0 - py, py - y1);
                    float d = Math.Max(sx, sy);
                    float cov = MathUtil.Clamp01(0.5f - d);
                    if (cov > 0f) Blend(x, y, c, cov);
                }
            }
        }

        public void FillRect(float x0, float y0, float x1, float y1, Rgba c)
        {
            FillRectGradient(x0, y0, x1, y1, c, c);
        }

        public void FillRoundedRect(float cx, float cy, float hw, float hh, float radius, Rgba c)
        {
            FillRoundedRectGradient(cx, cy, hw, hh, radius, c, c);
        }

        public void FillRoundedRectGradient(float cx, float cy, float hw, float hh, float radius, Rgba cTop, Rgba cBottom)
        {
            if (radius > hw) radius = hw;
            if (radius > hh) radius = hh;
            if (radius < 0f) radius = 0f;
            int ix0 = Bx0(cx - hw - 1f), iy0 = By0(cy - hh - 1f), ix1 = Bx1(cx + hw + 1f), iy1 = By1(cy + hh + 1f);
            float h = hh * 2f;
            if (h < 0.001f) h = 0.001f;
            for (int y = iy0; y <= iy1; y++)
            {
                float py = y + 0.5f;
                float dy = py - cy;
                Rgba col = Rgba.Lerp(cTop, cBottom, MathUtil.Clamp01((dy + hh) / h));
                for (int x = ix0; x <= ix1; x++)
                {
                    float dx = x + 0.5f - cx;
                    float qx = MathUtil.Abs(dx) - (hw - radius);
                    float qy = MathUtil.Abs(dy) - (hh - radius);
                    float ax = qx > 0f ? qx : 0f;
                    float ay = qy > 0f ? qy : 0f;
                    float outside = MathUtil.Sqrt(ax * ax + ay * ay);
                    float inside = MathUtil.Min(MathUtil.Max(qx, qy), 0f);
                    float d = outside + inside - radius;
                    float cov = MathUtil.Clamp01(0.5f - d);
                    if (cov > 0f) Blend(x, y, col, cov);
                }
            }
        }

        /// <summary>Filled rounded rect with an outline (border drawn inside the bounds).</summary>
        public void FillRoundedRectBordered(float cx, float cy, float hw, float hh, float radius, float border, Rgba fill, Rgba borderColor)
        {
            if (border > 0f)
            {
                FillRoundedRect(cx, cy, hw, hh, radius, borderColor);
                float innerRadius = radius - border;
                if (innerRadius < 0f) innerRadius = 0f;
                FillRoundedRect(cx, cy + border * 0.25f, hw - border, hh - border, innerRadius, borderColor);
            }
        }

        public void FillCircle(float cx, float cy, float r, Rgba c)
        {
            if (r <= 0f) return;
            int ix0 = Bx0(cx - r - 1f), iy0 = By0(cy - r - 1f), ix1 = Bx1(cx + r + 1f), iy1 = By1(cy + r + 1f);
            for (int y = iy0; y <= iy1; y++)
            {
                float dy = y + 0.5f - cy;
                for (int x = ix0; x <= ix1; x++)
                {
                    float dx = x + 0.5f - cx;
                    float d = MathUtil.Sqrt(dx * dx + dy * dy) - r;
                    float cov = MathUtil.Clamp01(0.5f - d);
                    if (cov > 0f) Blend(x, y, c, cov);
                }
            }
        }

        public void FillEllipse(float cx, float cy, float rx, float ry, Rgba c)
        {
            if (rx <= 0f || ry <= 0f) return;
            int ix0 = Bx0(cx - rx - 1f), iy0 = By0(cy - ry - 1f), ix1 = Bx1(cx + rx + 1f), iy1 = By1(cy + ry + 1f);
            float minR = MathUtil.Min(rx, ry);
            for (int y = iy0; y <= iy1; y++)
            {
                float dy = (y + 0.5f - cy) / ry;
                for (int x = ix0; x <= ix1; x++)
                {
                    float dx = (x + 0.5f - cx) / rx;
                    float k = MathUtil.Sqrt(dx * dx + dy * dy);
                    float d = (k - 1f) * minR;
                    float cov = MathUtil.Clamp01(0.5f - d);
                    if (cov > 0f) Blend(x, y, c, cov);
                }
            }
        }

        /// <summary>Ellipse with vertical gradient (cTop at the top edge, cBottom at the bottom edge).</summary>
        public void FillEllipseGradient(float cx, float cy, float rx, float ry, Rgba cTop, Rgba cBottom)
        {
            if (rx <= 0f || ry <= 0f) return;
            int ix0 = Bx0(cx - rx - 1f), iy0 = By0(cy - ry - 1f), ix1 = Bx1(cx + rx + 1f), iy1 = By1(cy + ry + 1f);
            float minR = MathUtil.Min(rx, ry);
            for (int y = iy0; y <= iy1; y++)
            {
                float py = y + 0.5f - cy;
                float dy = py / ry;
                Rgba col = Rgba.Lerp(cTop, cBottom, MathUtil.Clamp01((py + ry) / (2f * ry)));
                for (int x = ix0; x <= ix1; x++)
                {
                    float dx = (x + 0.5f - cx) / rx;
                    float k = MathUtil.Sqrt(dx * dx + dy * dy);
                    float d = (k - 1f) * minR;
                    float cov = MathUtil.Clamp01(0.5f - d);
                    if (cov > 0f) Blend(x, y, col, cov);
                }
            }
        }

        /// <summary>Filled ellipse restricted to a Y range (used to draw half-ellipses, tub rims and bands).</summary>
        public void FillEllipseClipped(float cx, float cy, float rx, float ry, Rgba c, float clipMinY, float clipMaxY)
        {
            FillEllipseRingClipped(cx, cy, rx, ry, 0f, 0f, c, clipMinY, clipMaxY);
        }

        /// <summary>Filled ellipse minus an inner hole ellipse, restricted to a Y range.</summary>
        public void FillEllipseRingClipped(float cx, float cy, float rx, float ry, float holeRx, float holeRy, Rgba c, float clipMinY, float clipMaxY)
        {
            if (rx <= 0f || ry <= 0f) return;
            int ix0 = Bx0(cx - rx - 1f), iy0 = By0(cy - ry - 1f), ix1 = Bx1(cx + rx + 1f), iy1 = By1(cy + ry + 1f);
            float minR = MathUtil.Min(rx, ry);
            bool hasHole = holeRx > 0f && holeRy > 0f;
            float holeMinR = hasHole ? MathUtil.Min(holeRx, holeRy) : 1f;
            for (int y = iy0; y <= iy1; y++)
            {
                float py = y + 0.5f;
                if (py < clipMinY || py > clipMaxY) continue;
                float dy = (py - cy) / ry;
                float dy2 = dy * dy;
                if (dy2 >= 1f) continue;
                for (int x = ix0; x <= ix1; x++)
                {
                    float px = x + 0.5f;
                    float dx = (px - cx) / rx;
                    float k = MathUtil.Sqrt(dx * dx + dy2);
                    float d = (k - 1f) * minR;
                    float cov = MathUtil.Clamp01(0.5f - d);
                    if (cov <= 0f) continue;
                    if (hasHole)
                    {
                        float hdx = (px - cx) / holeRx;
                        float hdy = (py - cy) / holeRy;
                        float hk = MathUtil.Sqrt(hdx * hdx + hdy * hdy);
                        float hd = (hk - 1f) * holeMinR;
                        float holeCov = MathUtil.Clamp01(0.5f - hd);
                        cov *= (1f - holeCov);
                        if (cov <= 0f) continue;
                    }
                    Blend(x, y, c, cov);
                }
            }
        }

        /// <summary>Ring (annulus) centred at cx, cy with outer radius r and thickness w.</summary>
        public void StrokeCircle(float cx, float cy, float r, float w, Rgba c)
        {
            float ro = r + w * 0.5f;
            int ix0 = Bx0(cx - ro - 1f), iy0 = By0(cy - ro - 1f), ix1 = Bx1(cx + ro + 1f), iy1 = By1(cy + ro + 1f);
            for (int y = iy0; y <= iy1; y++)
            {
                float dy = y + 0.5f - cy;
                for (int x = ix0; x <= ix1; x++)
                {
                    float dx = x + 0.5f - cx;
                    float d = MathUtil.Abs(MathUtil.Sqrt(dx * dx + dy * dy) - r) - w * 0.5f;
                    float cov = MathUtil.Clamp01(0.5f - d);
                    if (cov > 0f) Blend(x, y, c, cov);
                }
            }
        }

        /// <summary>Stroke between two points with rounded caps.</summary>
        public void StrokeLine(float x0, float y0, float x1, float y1, float width, Rgba c)
        {
            float hw = width * 0.5f;
            int ix0 = Bx0(MathUtil.Min(x0, x1) - hw - 1f), iy0 = By0(MathUtil.Min(y0, y1) - hw - 1f);
            int ix1 = Bx1(MathUtil.Max(x0, x1) + hw + 1f), iy1 = By1(MathUtil.Max(y0, y1) + hw + 1f);
            float ex = x1 - x0, ey = y1 - y0;
            float len2 = ex * ex + ey * ey;
            if (len2 < 1e-8f) len2 = 1e-8f;
            for (int y = iy0; y <= iy1; y++)
            {
                float py = y + 0.5f - y0;
                for (int x = ix0; x <= ix1; x++)
                {
                    float px = x + 0.5f - x0;
                    float t = (px * ex + py * ey) / len2;
                    if (t < 0f) t = 0f; else if (t > 1f) t = 1f;
                    float dx = px - ex * t, dy = py - ey * t;
                    float d = MathUtil.Sqrt(dx * dx + dy * dy) - hw;
                    float cov = MathUtil.Clamp01(0.5f - d);
                    if (cov > 0f) Blend(x, y, c, cov);
                }
            }
        }

        public void StrokePolyline(Vec2[] pts, float width, Rgba c, bool closed)
        {
            if (pts == null || pts.Length < 2) return;
            for (int i = 0; i < pts.Length - 1; i++)
                StrokeLine(pts[i].X, pts[i].Y, pts[i + 1].X, pts[i + 1].Y, width, c);
            if (closed) StrokeLine(pts[pts.Length - 1].X, pts[pts.Length - 1].Y, pts[0].X, pts[0].Y, width, c);
        }

        /// <summary>Filled simple polygon (even-odd rule) with anti-aliased edges.</summary>
        public void FillPolygon(Vec2[] pts, Rgba c)
        {
            if (pts == null || pts.Length < 3) return;
            float minX = pts[0].X, maxX = pts[0].X, minY = pts[0].Y, maxY = pts[0].Y;
            for (int i = 1; i < pts.Length; i++)
            {
                if (pts[i].X < minX) minX = pts[i].X;
                if (pts[i].X > maxX) maxX = pts[i].X;
                if (pts[i].Y < minY) minY = pts[i].Y;
                if (pts[i].Y > maxY) maxY = pts[i].Y;
            }
            int ix0 = Bx0(minX - 1f), iy0 = By0(minY - 1f), ix1 = Bx1(maxX + 1f), iy1 = By1(maxY + 1f);
            int n = pts.Length;
            for (int y = iy0; y <= iy1; y++)
            {
                float py = y + 0.5f;
                for (int x = ix0; x <= ix1; x++)
                {
                    float px = x + 0.5f;
                    bool inside = false;
                    float minDist2 = float.MaxValue;
                    for (int i = 0, j = n - 1; i < n; j = i++)
                    {
                        float ax = pts[j].X, ay = pts[j].Y, bx = pts[i].X, by = pts[i].Y;
                        if (((ay > py) != (by > py)) && (px < (bx - ax) * (py - ay) / (by - ay) + ax))
                            inside = !inside;
                        float ex = bx - ax, ey = by - ay;
                        float len2 = ex * ex + ey * ey;
                        float t = len2 > 1e-8f ? ((px - ax) * ex + (py - ay) * ey) / len2 : 0f;
                        if (t < 0f) t = 0f; else if (t > 1f) t = 1f;
                        float dx = px - (ax + ex * t), dy = py - (ay + ey * t);
                        float dd = dx * dx + dy * dy;
                        if (dd < minDist2) minDist2 = dd;
                    }
                    float dist = MathUtil.Sqrt(minDist2);
                    float sd = inside ? -dist : dist;
                    float cov = MathUtil.Clamp01(0.5f - sd);
                    if (cov > 0f) Blend(x, y, c, cov);
                }
            }
        }

        /// <summary>Copy another canvas over this one at (dx, dy) with straight alpha blending.</summary>
        public void BlitBlend(Canvas src, int dx, int dy)
        {
            for (int y = 0; y < src.H; y++)
            {
                int ty = y + dy;
                if (ty < 0 || ty >= H) continue;
                int sx0 = dx < 0 ? -dx : 0;
                int sx1 = dx + src.W > W ? W - dx : src.W;
                for (int x = sx0; x < sx1; x++)
                {
                    int si = (y * src.W + x) * 4;
                    byte a = src.Px[si + 3];
                    if (a == 0) continue;
                    int ti = (ty * W + x + dx) * 4;
                    if (a == 255)
                    {
                        Px[ti] = src.Px[si]; Px[ti + 1] = src.Px[si + 1]; Px[ti + 2] = src.Px[si + 2]; Px[ti + 3] = 255;
                        continue;
                    }
                    float sa = a * (1f / 255f);
                    float da = Px[ti + 3] * (1f / 255f);
                    float outA = sa + da * (1f - sa);
                    if (outA < 0.0001f) { Px[ti] = 0; Px[ti + 1] = 0; Px[ti + 2] = 0; Px[ti + 3] = 0; continue; }
                    float inv = 1f / outA;
                    Px[ti] = (byte)((src.Px[si] * sa + Px[ti] * da * (1f - sa)) * inv + 0.5f);
                    Px[ti + 1] = (byte)((src.Px[si + 1] * sa + Px[ti + 1] * da * (1f - sa)) * inv + 0.5f);
                    Px[ti + 2] = (byte)((src.Px[si + 2] * sa + Px[ti + 2] * da * (1f - sa)) * inv + 0.5f);
                    Px[ti + 3] = (byte)(outA * 255f + 0.5f);
                }
            }
        }

        /// <summary>Straight-alpha blit of a whole sprite scaled by `scale` (destination size =
        /// source size * scale) with a global alpha.  Enlarging uses bilinear sampling, shrinking
        /// integrates the covered source footprint so small sprites stay smooth (no dropped pixels).</summary>
        public void BlitBlendScaled(Canvas src, float dx, float dy, float scale, float alpha)
        {
            if (scale <= 0.0001f || alpha <= 0.001f) return;
            float dw = src.W * scale, dh = src.H * scale;
            int ix0 = (int)Math.Floor(dx), iy0 = (int)Math.Floor(dy);
            int ix1 = (int)Math.Ceiling(dx + dw), iy1 = (int)Math.Ceiling(dy + dh);
            if (ix0 < 0) ix0 = 0;
            if (iy0 < 0) iy0 = 0;
            if (ix1 > W) ix1 = W;
            if (iy1 > H) iy1 = H;
            byte[] sp = src.Px;
            int sw = src.W, sh = src.H;
            float inv = 1f / scale;
            if (scale >= 0.999f)
            {
                // enlarge (or 1:1): bilinear sample at pixel centres
                for (int y = iy0; y < iy1; y++)
                {
                    float v = ((y + 0.5f) - dy) * inv - 0.5f;
                    int v0 = (int)Math.Floor(v);
                    float fv = v - v0;
                    if (v0 < -1 || v0 >= sh) continue;
                    int v1 = v0 + 1;
                    if (v0 < 0) v0 = 0; if (v0 >= sh) v0 = sh - 1;
                    if (v1 < 0) v1 = 0; if (v1 >= sh) v1 = sh - 1;
                    for (int x = ix0; x < ix1; x++)
                    {
                        float u = ((x + 0.5f) - dx) * inv - 0.5f;
                        int u0 = (int)Math.Floor(u);
                        float fu = u - u0;
                        if (u0 < -1 || u0 >= sw) continue;
                        int u1 = u0 + 1;
                        if (u0 < 0) u0 = 0; if (u0 >= sw) u0 = sw - 1;
                        if (u1 < 0) u1 = 0; if (u1 >= sw) u1 = sw - 1;
                        float w00 = (1f - fu) * (1f - fv), w10 = fu * (1f - fv), w01 = (1f - fu) * fv, w11 = fu * fv;
                        int i00 = (v0 * sw + u0) * 4, i10 = (v0 * sw + u1) * 4, i01 = (v1 * sw + u0) * 4, i11 = (v1 * sw + u1) * 4;
                        float sa = (sp[i00 + 3] * w00 + sp[i10 + 3] * w10 + sp[i01 + 3] * w01 + sp[i11 + 3] * w11) * (1f / 255f);
                        if (sa <= 0.002f) continue;
                        float sr = (sp[i00] * sp[i00 + 3] * w00 + sp[i10] * sp[i10 + 3] * w10 + sp[i01] * sp[i01 + 3] * w01 + sp[i11] * sp[i11 + 3] * w11) * (1f / 255f);
                        float sg = (sp[i00 + 1] * sp[i00 + 3] * w00 + sp[i10 + 1] * sp[i10 + 3] * w10 + sp[i01 + 1] * sp[i01 + 3] * w01 + sp[i11 + 1] * sp[i11 + 3] * w11) * (1f / 255f);
                        float sb = (sp[i00 + 2] * sp[i00 + 3] * w00 + sp[i10 + 2] * sp[i10 + 3] * w10 + sp[i01 + 2] * sp[i01 + 3] * w01 + sp[i11 + 2] * sp[i11 + 3] * w11) * (1f / 255f);
                        float invA = 1f / (sa * 255f);
                        Blend(x, y, new Rgba(sr * invA, sg * invA, sb * invA, 1f), sa * alpha);
                    }
                }
            }
            else
            {
                // shrink: integrate every source pixel footprint intersecting the destination pixel
                for (int y = iy0; y < iy1; y++)
                {
                    float v0f = ((y) - dy) * inv, v1f = ((y + 1) - dy) * inv;
                    if (v1f <= 0f || v0f >= sh) continue;
                    if (v0f < 0f) v0f = 0f;
                    if (v1f > sh) v1f = sh;
                    int sv0 = (int)Math.Floor(v0f), sv1 = (int)Math.Ceiling(v1f);
                    for (int x = ix0; x < ix1; x++)
                    {
                        float u0f = ((x) - dx) * inv, u1f = ((x + 1) - dx) * inv;
                        if (u1f <= 0f || u0f >= sw) continue;
                        if (u0f < 0f) u0f = 0f;
                        if (u1f > sw) u1f = sw;
                        int su0 = (int)Math.Floor(u0f), su1 = (int)Math.Ceiling(u1f);
                        float sa = 0f, sr = 0f, sg = 0f, sb = 0f;
                        for (int sy = sv0; sy < sv1; sy++)
                        {
                            float fy = Math.Min(v1f, sy + 1f) - Math.Max(v0f, sy);
                            if (fy <= 0f) continue;
                            for (int sx = su0; sx < su1; sx++)
                            {
                                float fx = Math.Min(u1f, sx + 1f) - Math.Max(u0f, sx);
                                if (fx <= 0f) continue;
                                float wgt = fx * fy;
                                int si = (sy * sw + sx) * 4;
                                byte a = sp[si + 3];
                                if (a == 0) continue;
                                float aw = a * (1f / 255f) * wgt;
                                sa += aw;
                                sr += sp[si] * aw;
                                sg += sp[si + 1] * aw;
                                sb += sp[si + 2] * aw;
                            }
                        }
                        float area = (u1f - u0f) * (v1f - v0f);
                        if (area <= 0.0001f || sa <= 0.002f * area) continue;
                        float invSum = 1f / (sa * 255f);
                        float cov = MathUtil.Clamp01(sa / area) * alpha;
                        Blend(x, y, new Rgba(sr * invSum, sg * invSum, sb * invSum, 1f), cov);
                    }
                }
            }
        }

        /// <summary>Fast opaque copy of another canvas (no blending, ignores source alpha).</summary>
        public void Blit(Canvas src, int dx, int dy)
        {
            int rowBytes = src.W * 4;
            for (int y = 0; y < src.H; y++)
            {
                int ty = y + dy;
                if (ty < 0 || ty >= H) continue;
                int sOff = y * rowBytes;
                int tOff = (ty * W + dx) * 4;
                Buffer.BlockCopy(src.Px, sOff, Px, tOff, rowBytes);
            }
        }

        /// <summary>Straight-alpha blit of a source region onto this canvas at (dx, dy).</summary>
        public void BlitBlendRegion(Canvas src, int sx, int sy, int w, int h, int dx, int dy)
        {
            for (int y = 0; y < h; y++)
            {
                int ty = y + dy;
                if (ty < 0 || ty >= H) continue;
                int srow = sy + y;
                if (srow < 0 || srow >= src.H) continue;
                for (int x = 0; x < w; x++)
                {
                    int tx = x + dx;
                    if (tx < 0 || tx >= W) continue;
                    int scol = sx + x;
                    if (scol < 0 || scol >= src.W) continue;
                    int si = (srow * src.W + scol) * 4;
                    byte a = src.Px[si + 3];
                    if (a == 0) continue;
                    int ti = (ty * W + tx) * 4;
                    if (a == 255)
                    {
                        Px[ti] = src.Px[si]; Px[ti + 1] = src.Px[si + 1]; Px[ti + 2] = src.Px[si + 2]; Px[ti + 3] = 255;
                        continue;
                    }
                    float sa = a * (1f / 255f);
                    float da = Px[ti + 3] * (1f / 255f);
                    float outA = sa + da * (1f - sa);
                    if (outA < 0.0001f) continue;
                    float inv = 1f / outA;
                    Px[ti] = (byte)((src.Px[si] * sa + Px[ti] * da * (1f - sa)) * inv + 0.5f);
                    Px[ti + 1] = (byte)((src.Px[si + 1] * sa + Px[ti + 1] * da * (1f - sa)) * inv + 0.5f);
                    Px[ti + 2] = (byte)((src.Px[si + 2] * sa + Px[ti + 2] * da * (1f - sa)) * inv + 0.5f);
                    Px[ti + 3] = (byte)(outA * 255f + 0.5f);
                }
            }
        }

        /// <summary>Fast opaque copy of a region from src onto this canvas (ignores source alpha).</summary>
        public void BlitRegion(Canvas src, int sx, int sy, int w, int h, int dx, int dy)
        {
            int rowBytes = w * 4;
            for (int y = 0; y < h; y++)
            {
                int ty = y + dy;
                if (ty < 0 || ty >= H) continue;
                int sOff = ((y + sy) * src.W + sx) * 4;
                int tOff = (ty * W + dx) * 4;
                Buffer.BlockCopy(src.Px, sOff, Px, tOff, rowBytes);
            }
        }

        /// <summary>Copies the whole canvas as an opaque full-screen copy (RGBA).</summary>
        public void CopyFromOpaque(Canvas src)
        {
            Buffer.BlockCopy(src.Px, 0, Px, 0, Px.Length);
        }

        /// <summary>Copies the canvas into a bottom-up RGBA buffer (for Unity Texture2D.LoadRawTextureData).</summary>
        public void CopyRowsFlipped(byte[] dst)
        {
            int rowBytes = W * 4;
            for (int y = 0; y < H; y++)
            {
                Buffer.BlockCopy(Px, y * rowBytes, dst, (H - 1 - y) * rowBytes, rowBytes);
            }
        }

        /// <summary>Fast opaque vertical-gradient rectangle; no anti-aliasing (x1/y1 exclusive).</summary>
        public void FastRectGradient(int x0, int y0, int x1, int y1, Rgba cTop, Rgba cBottom)
        {
            if (x0 < 0) x0 = 0;
            if (y0 < 0) y0 = 0;
            if (x1 > W) x1 = W;
            if (y1 > H) y1 = H;
            if (x1 <= x0 || y1 <= y0) return;
            int h = y1 - y0;
            float inv = 1f / (h > 1 ? h - 1 : 1);
            byte[] p = Px;
            for (int y = y0; y < y1; y++)
            {
                float t = (y - y0) * inv;
                byte r = ToByte(cTop.R + (cBottom.R - cTop.R) * t);
                byte g = ToByte(cTop.G + (cBottom.G - cTop.G) * t);
                byte b = ToByte(cTop.B + (cBottom.B - cTop.B) * t);
                byte a = ToByte(cTop.A + (cBottom.A - cTop.A) * t);
                int i = (y * W + x0) * 4;
                if (a == 255)
                {
                    for (int x = x0; x < x1; x++) { p[i] = r; p[i + 1] = g; p[i + 2] = b; p[i + 3] = 255; i += 4; }
                }
                else
                {
                    for (int x = x0; x < x1; x++)
                    {
                        float sa = a * (1f / 255f);
                        float da = p[i + 3] * (1f / 255f);
                        if (da <= 0.001f) { p[i] = r; p[i + 1] = g; p[i + 2] = b; p[i + 3] = a; }
                        else
                        {
                            float outA = sa + da * (1f - sa);
                            float invA = 1f / outA;
                            p[i] = (byte)((r * sa + p[i] * da * (1f - sa)) * invA + 0.5f);
                            p[i + 1] = (byte)((g * sa + p[i + 1] * da * (1f - sa)) * invA + 0.5f);
                            p[i + 2] = (byte)((b * sa + p[i + 2] * da * (1f - sa)) * invA + 0.5f);
                            p[i + 3] = (byte)(outA * 255f + 0.5f);
                        }
                        i += 4;
                    }
                }
            }
        }

        /// <summary>Fast opaque horizontal-gradient rectangle (used for water / sky shading).</summary>
        public void FastRectGradientH(int x0, int y0, int x1, int y1, Rgba cLeft, Rgba cRight)
        {
            if (x0 < 0) x0 = 0;
            if (y0 < 0) y0 = 0;
            if (x1 > W) x1 = W;
            if (y1 > H) y1 = H;
            if (x1 <= x0 || y1 <= y0) return;
            int w = x1 - x0;
            float inv = 1f / (w > 1 ? w - 1 : 1);
            byte[] p = Px;
            for (int y = y0; y < y1; y++)
            {
                int i = (y * W + x0) * 4;
                for (int x = 0; x < w; x++)
                {
                    float t = x * inv;
                    p[i] = ToByte(cLeft.R + (cRight.R - cLeft.R) * t);
                    p[i + 1] = ToByte(cLeft.G + (cRight.G - cLeft.G) * t);
                    p[i + 2] = ToByte(cLeft.B + (cRight.B - cLeft.B) * t);
                    p[i + 3] = 255;
                    i += 4;
                }
            }
        }

        /// <summary>Horizontal alpha-blended gradient (cLeft at x0, cRight at x1), source-over.</summary>
        public void BlendRectGradientH(int x0, int y0, int x1, int y1, Rgba cLeft, Rgba cRight)
        {
            if (x0 < 0) x0 = 0;
            if (y0 < 0) y0 = 0;
            if (x1 > W) x1 = W;
            if (y1 > H) y1 = H;
            if (x1 <= x0 || y1 <= y0) return;
            int w = x1 - x0;
            float inv = 1f / (w > 1 ? w - 1 : 1);
            byte[] p = Px;
            for (int y = y0; y < y1; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float t = x * inv;
                    float r = cLeft.R + (cRight.R - cLeft.R) * t;
                    float g = cLeft.G + (cRight.G - cLeft.G) * t;
                    float b = cLeft.B + (cRight.B - cLeft.B) * t;
                    float a = cLeft.A + (cRight.A - cLeft.A) * t;
                    if (a <= 0.0005f) continue;
                    int i = ((y * W) + x0 + x) * 4;
                    float da = p[i + 3] * (1f / 255f);
                    if (da >= 0.999f)
                    {
                        float invA = 1f - a;
                        p[i] = (byte)(r * 255f * a + p[i] * invA + 0.5f);
                        p[i + 1] = (byte)(g * 255f * a + p[i + 1] * invA + 0.5f);
                        p[i + 2] = (byte)(b * 255f * a + p[i + 2] * invA + 0.5f);
                        p[i + 3] = 255;
                    }
                    else
                    {
                        float outA = a + da * (1f - a);
                        if (outA < 0.0001f) { p[i] = 0; p[i + 1] = 0; p[i + 2] = 0; p[i + 3] = 0; continue; }
                        float invA = 1f / outA;
                        p[i] = (byte)((r * 255f * a + p[i] * da * (1f - a)) * invA + 0.5f);
                        p[i + 1] = (byte)((g * 255f * a + p[i + 1] * da * (1f - a)) * invA + 0.5f);
                        p[i + 2] = (byte)((b * 255f * a + p[i + 2] * da * (1f - a)) * invA + 0.5f);
                        p[i + 3] = (byte)(outA * 255f + 0.5f);
                    }
                }
            }
        }

        /// <summary>Stroked circular arc. Angles in radians, 0 = +x (right), positive = clockwise on screen (y down).</summary>
        public void StrokeArc(float cx, float cy, float r, float w, float a0, float a1, Rgba c)
        {
            float ro = r + w * 0.5f;
            int ix0 = Bx0(cx - ro - 1f), iy0 = By0(cy - ro - 1f), ix1 = Bx1(cx + ro + 1f), iy1 = By1(cy + ro + 1f);
            float hw = w * 0.5f;
            while (a1 < a0) a1 += MathUtil.Pi * 2f;
            for (int y = iy0; y <= iy1; y++)
            {
                float dy = y + 0.5f - cy;
                for (int x = ix0; x <= ix1; x++)
                {
                    float dx = x + 0.5f - cx;
                    float d = MathUtil.Abs(MathUtil.Sqrt(dx * dx + dy * dy) - r) - hw;
                    if (d > 0.5f) continue;
                    float ang = (float)Math.Atan2(dy, dx);
                    float rel = ang - a0;
                    while (rel < 0f) rel += MathUtil.Pi * 2f;
                    if (rel > a1 - a0) continue;
                    float cov = MathUtil.Clamp01(0.5f - d);
                    if (cov > 0f) Blend(x, y, c, cov);
                }
            }
        }

        /// <summary>Filled ellipse rotated by angle (radians) with optional gradient along its local y axis.</summary>
        public void FillEllipseRotated(float cx, float cy, float rx, float ry, float angle, Rgba c)
        {
            if (rx <= 0f || ry <= 0f) return;
            float maxR = rx > ry ? rx : ry;
            int ix0 = Bx0(cx - maxR - 1f), iy0 = By0(cy - maxR - 1f), ix1 = Bx1(cx + maxR + 1f), iy1 = By1(cy + maxR + 1f);
            float cs = MathUtil.Cos(-angle), sn = MathUtil.Sin(-angle);
            float minR = MathUtil.Min(rx, ry);
            for (int y = iy0; y <= iy1; y++)
            {
                float py = y + 0.5f - cy;
                for (int x = ix0; x <= ix1; x++)
                {
                    float px = x + 0.5f - cx;
                    float lx = (px * cs - py * sn) / rx;
                    float ly = (px * sn + py * cs) / ry;
                    float k = MathUtil.Sqrt(lx * lx + ly * ly);
                    float d = (k - 1f) * minR;
                    float cov = MathUtil.Clamp01(0.5f - d);
                    if (cov > 0f) Blend(x, y, c, cov);
                }
            }
        }

        /// <summary>Draws an 8-bit alpha mask (font atlas region) tinted with colour, scaled to dw x dh.</summary>
        public void BlitAlphaMask(byte[] alpha, int atlasW, int atlasH, int sx, int sy, int sw, int sh, float dx, float dy, float dw, float dh, Rgba color)
        {
            if (sw <= 0 || sh <= 0 || dw <= 0f || dh <= 0f) return;
            int x0 = Bx0(dx), y0 = By0(dy), x1 = Bx1(dx + dw), y1 = By1(dy + dh);
            float invSx = sw / dw, invSy = sh / dh;
            for (int y = y0; y <= y1; y++)
            {
                float fy = (y + 0.5f - dy) * invSy;
                if (fy < 0f || fy >= sh) continue;
                int ay = sy + (int)fy;
                for (int x = x0; x <= x1; x++)
                {
                    float fx = (x + 0.5f - dx) * invSx;
                    if (fx < 0f || fx >= sw) continue;
                    int ax = sx + (int)fx;
                    byte a = alpha[ay * atlasW + ax];
                    if (a == 0) continue;
                    Blend(x, y, color, a * (1f / 255f));
                }
            }
        }

        /// <summary>Soft radial glow: additive-ish semi transparent circle fading out.</summary>
        public void FillGlow(float cx, float cy, float r, Rgba c, float power)
        {
            if (r <= 0f) return;
            int ix0 = Bx0(cx - r), iy0 = By0(cy - r), ix1 = Bx1(cx + r), iy1 = By1(cy + r);
            float inv = 1f / r;
            for (int y = iy0; y <= iy1; y++)
            {
                float dy = (y + 0.5f - cy) * inv;
                for (int x = ix0; x <= ix1; x++)
                {
                    float dx = (x + 0.5f - cx) * inv;
                    float k = 1f - (dx * dx + dy * dy);
                    if (k <= 0f) continue;
                    float cov = (float)Math.Pow(k, power);
                    Blend(x, y, c, cov);
                }
            }
        }
    }
}
