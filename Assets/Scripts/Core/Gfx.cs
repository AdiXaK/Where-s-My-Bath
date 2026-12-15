// Gfx.cs - the tiny software 2D rasterizer (Canvas, Noise), baked font atlases and
// text drawing, plus the UI widgets (buttons, panels, icons) built on top of them.
using System;
using System.Collections.Generic;

namespace Swompi.Core
{
    // =====================================================================
    //  Raster.cs
    // =====================================================================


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

    /// <summary>Deterministic hash based noise helpers.</summary>
    public static class Noise
    {
        public static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        public static float Value(float x, float y, int seed)
        {
            int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
            float tx = x - xi, ty = y - yi;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            float a = Hash(xi, yi, seed);
            float b = Hash(xi + 1, yi, seed);
            float c = Hash(xi, yi + 1, seed);
            float d = Hash(xi + 1, yi + 1, seed);
            float top = a + (b - a) * tx;
            float bot = c + (d - c) * tx;
            return top + (bot - top) * ty;
        }

        public static float Fbm(float x, float y, int seed, int octaves)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Value(x, y, seed + i * 31) * amp;
                norm += amp;
                x *= 2.03f; y *= 2.03f; amp *= 0.5f;
            }
            return sum / norm;
        }
    }

    // =====================================================================
    //  FontAtlas.cs
    // =====================================================================


    public sealed class Glyph
    {
        public short AtlasX, AtlasY, W, H, OffX, OffY, Adv16;
    }

    public sealed class FontFace
    {
        public string Name;
        public int Size, LineHeight, Ascent, Descent;
        public int AtlasW, AtlasH;
        public byte[] Alpha;
        public Glyph[] Glyphs;
        public Dictionary<char, int> Index;

        public int MeasureWidth(string text, float scale)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            int w = 0;
            for (int i = 0; i < text.Length; i++)
            {
                int gi = Find(text[i]);
                w += gi >= 0 ? Glyphs[gi].Adv16 : Size / 4;
            }
            return (int)(w * scale / 16f + 0.5f);
        }

        public int Find(char c)
        {
            int idx;
            if (Index.TryGetValue(c, out idx)) return idx;
            return -1;
        }
    }

    public static class Fonts
    {
        static bool loaded;
        static FontFace title, bold, text;
        static readonly Dictionary<char, int> emptyIndex = new Dictionary<char, int>();

        public static FontFace Title { get { Ensure(); return title; } }
        public static FontFace Bold { get { Ensure(); return bold; } }
        public static FontFace Text { get { Ensure(); return text; } }

        public static void Reset() { loaded = false; title = bold = text = null; }

        /// <summary>Optional provider installed by the host (Unity loads the TextAsset).</summary>
        public static Func<byte[]> BlobProvider;

        public static void LoadFromBlob(byte[] blob)
        {
            loaded = true;
            title = bold = text = null;
            int p = 0;
            if (blob[p++] != 'S' || blob[p++] != 'W' || blob[p++] != 'F' || blob[p++] != '1')
                return;
            p += 4; // version
            int count = BitConverter.ToInt32(blob, p); p += 4;
            string chars = FontData.Chars;
            for (int f = 0; f < count; f++)
            {
                int nameLen = BitConverter.ToUInt16(blob, p); p += 2;
                string name = System.Text.Encoding.UTF8.GetString(blob, p, nameLen); p += nameLen;
                var face = new FontFace();
                face.Name = name;
                face.Size = BitConverter.ToInt16(blob, p); p += 2;
                face.LineHeight = BitConverter.ToInt16(blob, p); p += 2;
                face.Ascent = BitConverter.ToInt16(blob, p); p += 2;
                face.Descent = BitConverter.ToInt16(blob, p); p += 2;
                p += 2;
                face.AtlasW = BitConverter.ToUInt16(blob, p); p += 2;
                face.AtlasH = BitConverter.ToUInt16(blob, p); p += 2;
                int glyphCount = BitConverter.ToInt32(blob, p); p += 4;
                int atlasBytes = BitConverter.ToInt32(blob, p); p += 4;
                face.Glyphs = new Glyph[glyphCount];
                for (int g = 0; g < glyphCount; g++)
                {
                    var gl = new Glyph();
                    gl.AtlasX = BitConverter.ToInt16(blob, p); p += 2;
                    gl.AtlasY = BitConverter.ToInt16(blob, p); p += 2;
                    gl.W = BitConverter.ToInt16(blob, p); p += 2;
                    gl.H = BitConverter.ToInt16(blob, p); p += 2;
                    gl.OffX = BitConverter.ToInt16(blob, p); p += 2;
                    gl.OffY = BitConverter.ToInt16(blob, p); p += 2;
                    gl.Adv16 = BitConverter.ToInt16(blob, p); p += 2;
                    face.Glyphs[g] = gl;
                }
                face.Alpha = new byte[atlasBytes];
                Buffer.BlockCopy(blob, p, face.Alpha, 0, atlasBytes);
                p += atlasBytes;
                face.Index = new Dictionary<char, int>(glyphCount);
                for (int g = 0; g < glyphCount && g < chars.Length; g++) face.Index[chars[g]] = g;
                if (name == "Title") title = face;
                else if (name == "Bold") bold = face;
                else if (name == "Text") text = face;
            }
        }

        static void Ensure()
        {
            if (loaded) return;
            loaded = true;
            byte[] blob = BlobProvider != null ? BlobProvider() : null;
            if (blob == null || blob.Length < 16) return;
            LoadFromBlob(blob);
        }
    }

    public enum TextAlign { Left = 0, Center = 1, Right = 2 }

    public static class TextDraw
    {
        /// <summary>Draws a single line of text. y is the TOP of the line box. Returns the text width in pixels.</summary>
        public static int Draw(Canvas c, FontFace f, string text, float x, float y, Rgba color, float scale = 1f, TextAlign align = TextAlign.Left, float shadowAlpha = 0f, float shadowOff = 2f)
        {
            if (f == null || string.IsNullOrEmpty(text)) return 0;
            int width = f.MeasureWidth(text, scale);
            float ox = x;
            if (align == TextAlign.Center) ox = x - width * 0.5f;
            else if (align == TextAlign.Right) ox = x - width;
            if (shadowAlpha > 0f)
                DrawRaw(c, f, text, ox + shadowOff * scale, y + shadowOff * scale, new Rgba(0f, 0f, 0f, shadowAlpha * color.A), scale);
            DrawRaw(c, f, text, ox, y, color, scale);
            return width;
        }

        static void DrawRaw(Canvas c, FontFace f, string text, float x, float y, Rgba color, float scale)
        {
            float pen = x;
            float baseLine = y + f.Ascent * scale;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch == '\n') continue;
                int gi = f.Find(ch);
                if (gi < 0)
                {
                    pen += f.Size * 0.25f * scale;
                    continue;
                }
                Glyph g = f.Glyphs[gi];
                if (g.W > 0 && g.H > 0)
                {
                    float dx = pen + g.OffX * scale;
                    float dy = baseLine + g.OffY * scale;
                    c.BlitAlphaMask(f.Alpha, f.AtlasW, f.AtlasH, g.AtlasX, g.AtlasY, g.W, g.H, dx, dy, g.W * scale, g.H * scale, color);
                }
                pen += g.Adv16 * scale / 16f;
            }
        }

        /// <summary>Word-wrapped paragraph. Returns the bottom y after drawing.</summary>
        public static float DrawWrapped(Canvas c, FontFace f, string text, float x, float y, float maxWidth, Rgba color, float scale = 1f, TextAlign align = TextAlign.Left, float lineSpacing = 1.12f, float shadowAlpha = 0f)
        {
            if (f == null || string.IsNullOrEmpty(text)) return y;
            string[] words = text.Split(' ');
            string line = "";
            float cy = y;
            float lineH = f.LineHeight * scale * lineSpacing;
            for (int i = 0; i < words.Length; i++)
            {
                string w = words[i];
                if (w.Length == 0) continue;
                string candidate = line.Length == 0 ? w : line + " " + w;
                if (f.MeasureWidth(candidate, scale) > maxWidth && line.Length > 0)
                {
                    float ax = align == TextAlign.Center ? x + maxWidth * 0.5f : (align == TextAlign.Right ? x + maxWidth : x);
                    Draw(c, f, line, ax, cy, color, scale, align, shadowAlpha);
                    cy += lineH;
                    line = w;
                }
                else
                {
                    line = candidate;
                }
            }
            if (line.Length > 0)
            {
                float ax = align == TextAlign.Center ? x + maxWidth * 0.5f : (align == TextAlign.Right ? x + maxWidth : x);
                Draw(c, f, line, ax, cy, color, scale, align, shadowAlpha);
                cy += lineH;
            }
            return cy;
        }
    }

    // =====================================================================
    //  FontData.cs
    // =====================================================================


    public static class FontData
    {
        public const string Chars = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~«»—–…№·×АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя";
    }

    // =====================================================================
    //  Ui.cs
    // =====================================================================


    public enum IconId
    {
        None = 0, Play, Star, Clock, Lock, Back, Restart, SoundOn, SoundOff, Duck, Gear, Droplet, Check, Pause, Cross, Heart, MenuList
    }

    public struct UiButton
    {
        public float X, Y, W, H;
        public int Id;
        public int Param;
        public ButtonStyle Style;
        public string Label;
        public IconId Icon;
        public bool Enabled;
        public float LabelScale;
    }

    public static class Ui
    {
        public static Rgba A(Rgba c, float a) { return new Rgba(c.R, c.G, c.B, a); }
        public static Rgba Mul(Rgba c, float k) { return new Rgba(c.R * k, c.G * k, c.B * k, c.A); }
        public static Rgba Lighten(Rgba c, float t) { return new Rgba(c.R + (1f - c.R) * t, c.G + (1f - c.G) * t, c.B + (1f - c.B) * t, c.A); }
        public static Rgba Darken(Rgba c, float t) { return new Rgba(c.R * (1f - t), c.G * (1f - t), c.B * (1f - t), c.A); }

        public static void StyleColors(ButtonStyle style, out Rgba top, out Rgba bottom, out Rgba lip, out Rgba text)
        {
            switch (style)
            {
                case ButtonStyle.Green: top = Ui.Lighten(Theme.BtnGreen, 0.22f); bottom = Theme.BtnGreen; lip = Theme.BtnGreenDark; text = Theme.TextLight; break;
                case ButtonStyle.Blue: top = Ui.Lighten(Theme.BtnBlue, 0.22f); bottom = Theme.BtnBlue; lip = Theme.BtnBlueDark; text = Theme.TextLight; break;
                case ButtonStyle.Red: top = Ui.Lighten(Theme.BtnRed, 0.22f); bottom = Theme.BtnRed; lip = Theme.BtnRedDark; text = Theme.TextLight; break;
                case ButtonStyle.Yellow: top = Ui.Lighten(Theme.BtnYellow, 0.3f); bottom = Theme.BtnYellow; lip = Theme.BtnYellowDark; text = Theme.TextDark; break;
                case ButtonStyle.Cyan: top = Ui.Lighten(Theme.BtnCyan, 0.42f); bottom = Theme.BtnCyan; lip = Theme.BtnCyanDark; text = Theme.TextLight; break;
                case ButtonStyle.Grey: top = Ui.Lighten(Theme.BtnGrey, 0.2f); bottom = Theme.BtnGrey; lip = Theme.BtnGreyDark; text = Theme.TextLight; break;
                default: top = new Rgba(0.22f, 0.32f, 0.4f); bottom = new Rgba(0.14f, 0.22f, 0.29f); lip = new Rgba(0.07f, 0.12f, 0.16f); text = Theme.TextLight; break;
            }
        }

        /// <summary>Rounded button with a 3D lip. press01 shifts it down and removes the lip.</summary>
        public static void DrawButton(Canvas c, UiButton b, float hover, float press, float time, float alpha = 1f)
        {
            Rgba top, bottom, lip, textC;
            StyleColors(b.Style, out top, out bottom, out lip, out textC);
            if (!b.Enabled)
            {
                top = new Rgba(0.55f, 0.6f, 0.64f); bottom = new Rgba(0.45f, 0.5f, 0.54f); lip = new Rgba(0.32f, 0.36f, 0.4f); textC = new Rgba(0.85f, 0.88f, 0.9f);
            }
            float lipH = b.H * 0.11f;
            float cx = b.X + b.W * 0.5f;
            float cy = b.Y + b.H * 0.5f;
            float lift = hover * 2f - press * (lipH + 1f);
            float hw = b.W * 0.5f, hh = b.H * 0.5f - lipH * 0.5f;
            float rad = MathUtil.Min(hh, 18f);
            cy -= lipH * 0.5f;
            float a = alpha;
            // shadow
            c.FillRoundedRect(cx, cy + lipH * 0.9f + 4f, hw, hh, rad, new Rgba(0f, 0f, 0f, 0.28f * a));
            // lip
            if (press < 0.95f)
                c.FillRoundedRect(cx, cy + lipH * (1f - press) + lift, hw, hh, rad, A(lip, a));
            // outline
            Rgba outline = b.Enabled ? Theme.BtnOutline : new Rgba(0.2f, 0.24f, 0.28f);
            c.FillRoundedRect(cx, cy + lift, hw + 2.5f, hh + 2.5f, rad + 2.5f, A(outline, a));
            // face
            if (hover > 0.01f && b.Enabled)
            {
                top = Lighten(top, 0.12f * hover);
                bottom = Lighten(bottom, 0.08f * hover);
            }
            c.FillRoundedRectGradient(cx, cy + lift, hw, hh, rad, A(top, a), A(bottom, a));
            // gloss
            c.FillRoundedRect(cx, cy + lift - hh * 0.42f, hw - 8f, hh * 0.34f, rad * 0.6f, new Rgba(1f, 1f, 1f, 0.22f * a));
            // label + icon
            float scale = b.LabelScale > 0f ? b.LabelScale : MathUtil.Clamp(b.H / 95f, 0.46f, 0.82f);
            FontFace f = Fonts.Bold;
            string label = b.Label ?? "";
            int tw = textC.A > 0 ? f.MeasureWidth(label, scale) : 0;
            float iconS = hh * 1.05f;
            bool hasIcon = b.Icon != IconId.None;
            float gap = (hasIcon && tw > 0) ? iconS * 0.45f : 0f;
            float total = tw + (hasIcon ? iconS + gap : 0f);
            float startX = cx - total * 0.5f;
            float ty = cy + lift - f.LineHeight * scale * 0.5f + 1f;
            if (hasIcon)
            {
                DrawIcon(c, b.Icon, startX + iconS * 0.5f, cy + lift - 1f, iconS, textC, time, a);
                startX += iconS + gap;
            }
            if (tw > 0)
            {
                TextDraw.Draw(c, f, label, startX, ty, A(textC, a), scale, TextAlign.Left, 0.28f * a, 1.6f);
            }
        }

        public static void DrawIconButton(Canvas c, float cx, float cy, float r, IconId icon, float hover, float press, float time, float alpha = 1f)
        {
            float lift = hover * 1.5f - press * 3f;
            c.FillRoundedRect(cx, cy + 4f, r, r, r * 0.42f, new Rgba(0f, 0f, 0f, 0.3f * alpha));
            c.FillRoundedRect(cx, cy + 2f + lift, r, r, r * 0.42f, A(new Rgba(0.05f, 0.1f, 0.14f), alpha));
            if (press < 0.95f) c.FillRoundedRect(cx, cy + 2f + lift, r, r, r * 0.42f, A(new Rgba(0.05f, 0.1f, 0.14f), alpha));
            c.FillRoundedRect(cx, cy + lift, r + 2f, r + 2f, r * 0.42f + 2f, A(new Rgba(0.06f, 0.11f, 0.15f), alpha));
            Rgba top = Lighten(new Rgba(0.26f, 0.38f, 0.47f), 0.18f * hover);
            Rgba bottom = Lighten(new Rgba(0.16f, 0.25f, 0.32f), 0.08f * hover);
            c.FillRoundedRectGradient(cx, cy + lift, r, r, r * 0.42f, A(top, alpha), A(bottom, alpha));
            c.FillRoundedRect(cx, cy + lift - r * 0.45f, r - 5f, r * 0.3f, r * 0.25f, new Rgba(1f, 1f, 1f, 0.14f * alpha));
            DrawIcon(c, icon, cx, cy + lift, r * 1.15f, Theme.TextLight, time, alpha);
        }

        public static void DrawPanel(Canvas c, float cx, float cy, float hw, float hh, float radius = 26f, float alpha = 1f, Rgba? borderColor = null)
        {
            // drop shadow
            c.FillRoundedRect(cx, cy + 10f, hw + 6f, hh + 6f, radius + 6f, new Rgba(0f, 0f, 0f, 0.32f * alpha));
            Rgba bc = borderColor ?? Theme.PanelBorder;
            c.FillRoundedRect(cx, cy, hw + 5f, hh + 5f, radius + 5f, A(bc, alpha));
            c.FillRoundedRectGradient(cx, cy, hw, hh, radius, A(Theme.Panel, alpha), A(Theme.PanelShade, alpha));
            // inner gloss line
            c.FillRoundedRect(cx, cy - hh + 10f, hw - 14f, 5f, 5f, new Rgba(1f, 1f, 1f, 0.55f * alpha));
        }

        public static void DrawRoundedOutline(Canvas c, float cx, float cy, float hw, float hh, float r, float w, Rgba col)
        {
            float hwd = w * 0.5f;
            // straight sides
            c.FillRect(cx - hw + r, cy - hh - hwd, cx + hw - r, cy - hh + hwd, col);
            c.FillRect(cx - hw + r, cy + hh - hwd, cx + hw - r, cy + hh + hwd, col);
            c.FillRect(cx - hw - hwd, cy - hh + r, cx - hw + hwd, cy + hh - r, col);
            c.FillRect(cx + hw - hwd, cy - hh + r, cx + hw + hwd, cy + hh - r, col);
            // corner arcs: top-left centre (cx-hw+r, cy-hh+r), angles from pi to 1.5pi etc (y down)
            float tl = MathUtil.Pi, tr = MathUtil.Pi * 1.5f, br = 0f, bl = MathUtil.Pi * 0.5f;
            c.StrokeArc(cx - hw + r, cy - hh + r, r, w, tl, tl + MathUtil.Pi * 0.5f, col);
            c.StrokeArc(cx + hw - r, cy - hh + r, r, w, tr, tr + MathUtil.Pi * 0.5f, col);
            c.StrokeArc(cx + hw - r, cy + hh - r, r, w, br, br + MathUtil.Pi * 0.5f, col);
            c.StrokeArc(cx - hw + r, cy + hh - r, r, w, bl, bl + MathUtil.Pi * 0.5f, col);
        }

        static Vec2[] starBuf = new Vec2[10];

        /// <summary>Five-pointed star. pop in 0..1 scales it in with a bounce.</summary>
        public static void DrawStar(Canvas c, float cx, float cy, float r, bool filled, float time, float pop = 1f, float alpha = 1f)
        {
            if (pop <= 0.001f) return;
            float sc = pop < 1f ? (1f - (1f - pop) * (1f - pop)) * (1f + 0.25f * MathUtil.Sin(pop * MathUtil.Pi)) : 1f;
            float rr = r * sc;
            float rot = -MathUtil.Pi * 0.5f;
            for (int i = 0; i < 10; i++)
            {
                float rad = (i & 1) == 0 ? rr : rr * 0.48f;
                float a = rot + i * MathUtil.Pi / 5f;
                starBuf[i] = new Vec2(cx + MathUtil.Cos(a) * rad, cy + MathUtil.Sin(a) * rad);
            }
            if (filled)
            {
                if (pop > 0.6f) c.FillGlow(cx, cy, rr * 2.1f, new Rgba(1f, 0.85f, 0.3f, 0.22f * alpha), 1.6f);
                // outline (bigger star behind)
                Vec2[] outer = new Vec2[10];
                for (int i = 0; i < 10; i++) outer[i] = new Vec2(cx + (starBuf[i].X - cx) * 1.14f, cy + (starBuf[i].Y - cy) * 1.14f);
                c.FillPolygon(outer, A(Theme.StarGoldDark, alpha));
                c.FillPolygon(starBuf, A(Theme.StarGold, alpha));
                // highlight facet
                Vec2[] hi = { new Vec2(cx, cy), starBuf[0], new Vec2(cx + rr * 0.42f, cy - rr * 0.2f) };
                c.FillPolygon(hi, new Rgba(1f, 1f, 0.8f, 0.55f * alpha));
            }
            else
            {
                Vec2[] outer = new Vec2[10];
                for (int i = 0; i < 10; i++) outer[i] = new Vec2(cx + (starBuf[i].X - cx) * 1.1f, cy + (starBuf[i].Y - cy) * 1.1f);
                c.FillPolygon(outer, A(Theme.StarEmpty, alpha));
                Vec2[] inner = new Vec2[10];
                for (int i = 0; i < 10; i++) inner[i] = new Vec2(cx + (starBuf[i].X - cx) * 0.82f, cy + (starBuf[i].Y - cy) * 0.82f);
                c.FillPolygon(inner, A(Ui.Darken(Theme.StarEmpty, 0.35f), alpha));
            }
        }

        public static void DrawIcon(Canvas c, IconId icon, float cx, float cy, float s, Rgba col, float time, float alpha = 1f)
        {
            Rgba k = A(col, alpha);
            float r = s * 0.5f;
            switch (icon)
            {
                case IconId.Play:
                {
                    Vec2[] p = { new Vec2(cx - r * 0.55f, cy - r * 0.75f), new Vec2(cx + r * 0.8f, cy), new Vec2(cx - r * 0.55f, cy + r * 0.75f) };
                    c.FillPolygon(p, k);
                    break;
                }
                case IconId.Back:
                {
                    float w = s * 0.15f;
                    c.StrokeLine(cx + r * 0.55f, cy, cx - r * 0.5f, cy, w, k);
                    c.StrokeLine(cx - r * 0.5f, cy, cx - r * 0.02f, cy - r * 0.5f, w, k);
                    c.StrokeLine(cx - r * 0.5f, cy, cx - r * 0.02f, cy + r * 0.5f, w, k);
                    break;
                }
                case IconId.Restart:
                {
                    float w = s * 0.14f;
                    c.StrokeArc(cx, cy, r * 0.62f, w, -MathUtil.Pi * 0.35f, MathUtil.Pi * 1.25f, k);
                    // arrow head at the arc start (top right)
                    float ax = cx + MathUtil.Cos(-MathUtil.Pi * 0.35f) * r * 0.62f;
                    float ay = cy + MathUtil.Sin(-MathUtil.Pi * 0.35f) * r * 0.62f;
                    Vec2[] head = { new Vec2(ax - r * 0.42f, ay - r * 0.08f), new Vec2(ax + r * 0.2f, ay - r * 0.42f), new Vec2(ax + r * 0.22f, ay + r * 0.22f) };
                    c.FillPolygon(head, k);
                    break;
                }
                case IconId.SoundOn:
                case IconId.SoundOff:
                {
                    Vec2[] sp = { new Vec2(cx - r * 0.8f, cy - r * 0.28f), new Vec2(cx - r * 0.42f, cy - r * 0.28f), new Vec2(cx + r * 0.05f, cy - r * 0.72f), new Vec2(cx + r * 0.05f, cy + r * 0.72f), new Vec2(cx - r * 0.42f, cy + r * 0.28f), new Vec2(cx - r * 0.8f, cy + r * 0.28f) };
                    c.FillPolygon(sp, k);
                    if (icon == IconId.SoundOn)
                    {
                        c.StrokeArc(cx + r * 0.1f, cy, r * 0.45f, s * 0.11f, -0.75f, 0.75f, k);
                        c.StrokeArc(cx + r * 0.1f, cy, r * 0.8f, s * 0.11f, -0.7f, 0.7f, k);
                    }
                    else
                    {
                        c.StrokeLine(cx + r * 0.25f, cy - r * 0.32f, cx + r * 0.8f, cy + r * 0.32f, s * 0.13f, k);
                        c.StrokeLine(cx + r * 0.8f, cy - r * 0.32f, cx + r * 0.25f, cy + r * 0.32f, s * 0.13f, k);
                    }
                    break;
                }
                case IconId.Clock:
                {
                    c.StrokeCircle(cx, cy, r * 0.72f, s * 0.13f, k);
                    c.StrokeLine(cx, cy, cx, cy - r * 0.48f, s * 0.12f, k);
                    c.StrokeLine(cx, cy, cx + r * 0.36f, cy + r * 0.15f, s * 0.12f, k);
                    break;
                }
                case IconId.Lock:
                {
                    c.FillRoundedRect(cx, cy + r * 0.25f, r * 0.72f, r * 0.58f, r * 0.16f, k);
                    c.StrokeArc(cx, cy - r * 0.28f, r * 0.42f, s * 0.15f, MathUtil.Pi, MathUtil.Pi * 2f, k);
                    c.FillCircle(cx, cy + r * 0.22f, r * 0.16f, new Rgba(0.25f, 0.32f, 0.38f, 0.8f * alpha));
                    break;
                }
                case IconId.Check:
                {
                    c.StrokeLine(cx - r * 0.6f, cy + r * 0.05f, cx - r * 0.15f, cy + r * 0.5f, s * 0.17f, k);
                    c.StrokeLine(cx - r * 0.15f, cy + r * 0.5f, cx + r * 0.65f, cy - r * 0.45f, s * 0.17f, k);
                    break;
                }
                case IconId.Cross:
                {
                    c.StrokeLine(cx - r * 0.55f, cy - r * 0.55f, cx + r * 0.55f, cy + r * 0.55f, s * 0.17f, k);
                    c.StrokeLine(cx + r * 0.55f, cy - r * 0.55f, cx - r * 0.55f, cy + r * 0.55f, s * 0.17f, k);
                    break;
                }
                case IconId.Pause:
                {
                    c.FillRoundedRect(cx - r * 0.36f, cy, r * 0.2f, r * 0.68f, r * 0.08f, k);
                    c.FillRoundedRect(cx + r * 0.36f, cy, r * 0.2f, r * 0.68f, r * 0.08f, k);
                    break;
                }
                case IconId.MenuList:
                {
                    for (int i = -1; i <= 1; i++) c.FillRoundedRect(cx, cy + i * r * 0.5f, r * 0.68f, r * 0.1f, r * 0.08f, k);
                    break;
                }
                case IconId.Star:
                {
                    DrawStar(c, cx, cy, r * 0.95f, true, time, 1f, alpha);
                    break;
                }
                case IconId.Droplet:
                {
                    DrawDroplet(c, cx, cy, s * 1.05f, k);
                    break;
                }
                case IconId.Duck:
                {
                    DrawMiniDuck(c, cx, cy, s * 1.2f, k);
                    break;
                }
                case IconId.Gear:
                {
                    DrawMiniGear(c, cx, cy, s * 0.95f, k);
                    break;
                }
                case IconId.Heart:
                {
                    c.FillCircle(cx - r * 0.34f, cy - r * 0.2f, r * 0.42f, k);
                    c.FillCircle(cx + r * 0.34f, cy - r * 0.2f, r * 0.42f, k);
                    Vec2[] h = { new Vec2(cx - r * 0.74f, cy - r * 0.02f), new Vec2(cx + r * 0.74f, cy - r * 0.02f), new Vec2(cx, cy + r * 0.82f) };
                    c.FillPolygon(h, k);
                    break;
                }
            }
        }

        public static void DrawDroplet(Canvas c, float cx, float cy, float s, Rgba col)
        {
            float r = s * 0.36f;
            c.FillCircle(cx, cy + s * 0.16f, r, col);
            Vec2[] p = { new Vec2(cx, cy - s * 0.52f), new Vec2(cx - r * 0.94f, cy + s * 0.08f), new Vec2(cx + r * 0.94f, cy + s * 0.08f) };
            c.FillPolygon(p, col);
            c.FillEllipse(cx - r * 0.35f, cy + s * 0.1f, r * 0.22f, r * 0.36f, new Rgba(1f, 1f, 1f, 0.5f * col.A));
        }

        public static void DrawMiniDuck(Canvas c, float cx, float cy, float s, Rgba col)
        {
            // silhouette duck
            c.FillEllipse(cx - s * 0.08f, cy + s * 0.14f, s * 0.4f, s * 0.27f, col);
            c.FillCircle(cx + s * 0.2f, cy - s * 0.2f, s * 0.23f, col);
            Vec2[] tail = { new Vec2(cx - s * 0.36f, cy + s * 0.08f), new Vec2(cx - s * 0.62f, cy - s * 0.16f), new Vec2(cx - s * 0.3f, cy + s * 0.3f) };
            c.FillPolygon(tail, col);
            c.FillEllipse(cx + s * 0.44f, cy - s * 0.17f, s * 0.14f, s * 0.07f, col);
            c.FillCircle(cx + s * 0.26f, cy - s * 0.25f, s * 0.04f, new Rgba(0.05f, 0.08f, 0.12f, 0.8f * col.A));
        }

        public static void DrawMiniGear(Canvas c, float cx, float cy, float s, Rgba col)
        {
            float r = s * 0.34f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * MathUtil.Pi / 4f;
                c.FillCircle(cx + MathUtil.Cos(a) * r, cy + MathUtil.Sin(a) * r, s * 0.11f, col);
            }
            c.FillCircle(cx, cy, r, col);
            c.FillCircle(cx, cy, r * 0.42f, new Rgba(0.09f, 0.14f, 0.18f, col.A));
        }

        /// <summary>Star counter used in the level select and menu.</summary>
        public static void DrawStarIcons(Canvas c, float x, float cy, float r, float gap, int filledCount, float time, float alpha = 1f, float pop = 1f)
        {
            for (int i = 0; i < 3; i++)
                DrawStar(c, x + r + i * (2f * r + gap), cy, r, i < filledCount, time, i < filledCount ? pop : 1f, alpha);
        }

        // ------------------------------------------------------------
        //  Small helpers used in several places
        // ------------------------------------------------------------

        public static void DrawDrip(Canvas c, float x, float y, float t, float period, float fallLen, Rgba col)
        {
            float ph = t / period;
            float f = ph - (float)Math.Floor(ph);
            float grow = MathUtil.Clamp01(f / 0.35f);
            float y0 = y;
            float d = grow * 4f;
            c.FillEllipse(x, y0 + d, 2.2f + grow * 1.5f, 2.6f + grow * 2f, col);
            if (f > 0.35f)
            {
                float ff = (f - 0.35f) / 0.65f;
                float yy = y0 + 6f + ff * ff * fallLen;
                float a = col.A * (1f - ff * 0.8f);
                c.FillEllipse(x, yy, 2.6f, 5.5f + ff * 3f, new Rgba(col.R, col.G, col.B, a));
            }
        }
    }
}
