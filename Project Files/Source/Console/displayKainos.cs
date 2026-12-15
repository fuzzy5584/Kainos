/*  displayKainos.cs

This file is part of Kainos, a program that implements a Software-Defined Radio.
Kainos is based on Thetis : https://github.com/ramdor/Thetis

Copyright (C) 2026 Justin Cron K7JUS

This program is free software: you can redistribute it and/or modify
it under the terms of the GNU General Public License as published by
the Free Software Foundation, either version 3 of the License, or
(at your option) any later version.

This program is distributed in the hope that it will be useful,
but WITHOUT ANY WARRANTY; without even the implied warranty of
MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
GNU General Public License for more details.

You should have received a copy of the GNU General Public License
along with this program.  If not, see <https://www.gnu.org/licenses/>.
*/

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using SharpDX.Direct2D1;
using SharpDX.Mathematics.Interop;

namespace Thetis
{
    // Kainos's drawing on the panadapter (calls from DrawPanadapterDX2D in display.cs)
    partial class Display
    {
        // The RTTY terminal's mark and space tones on its receiver's panadapter: a gold line for mark and an ice line
        // for space, labelled near the bottom (the flag and the scale are at the top), where the decoder (with AFC, where it has moved them) is listening
        private static void drawKainosDigiMarkersDX2D(int rx, int W, int H, int nVerticalShift)
        {
            if (console == null || W <= 0 || _d2dRenderTarget == null) return;
            double[] tones;
            try { tones = console.KainosDigiMarkers(rx); } catch { return; }

            int low = rx == 1 ? rx_display_low : rx2_display_low;
            int high = rx == 1 ? rx_display_high : rx2_display_high;
            int fDiff = rx == 1 ? freq_diff : rx2_freq_diff;
            float width = high - low;
            if (width <= 0) return;

            if (tones == null)
            {
                drawKainosModuleMarkersDX2D(rx, W, H, nVerticalShift, low, fDiff, width);
                return;
            }
            if (console.MOX) return;

            SharpDX.Direct2D1.Brush[] brushes =
            {
                getDXBrushForColour(Color.FromArgb(0xd4, 0xad, 0x6a), 220),     // mark: Kainos gold
                getDXBrushForColour(Color.FromArgb(0x7f, 0xb0, 0xcc), 220),     // space: Kainos ice
            };
            string[] labels = { "M", "S" };
            float top = nVerticalShift + 18, bottom = nVerticalShift + H;
            float[] xs = new float[2];
            for (int i = 0; i < 2 && i < tones.Length; i++) xs[i] = (float)((tones[i] - low - fDiff) / width * W);
            for (int i = 0; i < tones.Length && i < 2; i++)
            {
                if (brushes[i] == null) continue;
                float x = xs[i];
                if (x < 0 || x > W) continue;
                drawLineDX2D(brushes[i], x, top, x, bottom, 2f);
                // each label on the outer side of its line, so the two don't run together
                bool leftSide = x < xs[1 - i];
                float ly = bottom - 40, lx = leftSide ? x - 13 : x + 3;
                _d2dRenderTarget.DrawText(labels[i], fontDX2d_callout, new SharpDX.Mathematics.Interop.RawRectangleF(lx, ly, lx + 16, ly + 16), brushes[i], DrawTextOptions.None);
            }
        }

        // A module's markers (IKainosHost.SetMarkers): a line each in its colour, labelled near the bottom; shown while
        // transmitting too (a digital-mode module marks where it sends)
        private static void drawKainosModuleMarkersDX2D(int rx, int W, int H, int nVerticalShift, int low, int fDiff, float width)
        {
            Kainos.Modules.KainosMarker[] ms;
            try { ms = console.KainosModuleMarkers(rx); } catch { return; }
            if (ms == null) return;
            float top = nVerticalShift + 18, bottom = nVerticalShift + H;
            for (int i = 0; i < ms.Length; i++)
            {
                Kainos.Modules.KainosMarker m = ms[i];
                if (m == null) continue;
                float x = (float)((m.OffsetHz - low - fDiff) / width * W);
                if (x < 0 || x > W) continue;
                SharpDX.Direct2D1.Brush b = getDXBrushForColour(m.Colour.IsEmpty ? Color.FromArgb(0xd4, 0xad, 0x6a) : m.Colour, 220);
                if (b == null) continue;
                drawLineDX2D(b, x, top, x, bottom, 2f);
                if (!string.IsNullOrEmpty(m.Label))
                {
                    float ly = bottom - 40 - (i % 2) * 16, lx = x + 3;
                    _d2dRenderTarget.DrawText(m.Label, fontDX2d_callout, new SharpDX.Mathematics.Interop.RawRectangleF(lx, ly, lx + 60, ly + 16), b, DrawTextOptions.None);
                }
            }
        }

        // The band plan (KainosBandPlan.cs): a band along the bottom of the panadapter (the top has the scale, the
        // slice flags and the spot tags). Its colour is the operator's privileges; its labels what each part of the
        // band is used for (CW, DIGITAL, SSB ...); ticks above it mark the popular spot frequencies (FT8, FT4 ...).
        // Not while transmitting.
        private static void drawKainosBandPlanDX2D(int rx, int W, int H, int nVerticalShift)
        {
            if (console == null || W <= 0 || _d2dRenderTarget == null || console.MOX) return;
            List<KeyValuePair<float[], KainosBandPlan.Kind>> spans;
            try { spans = console.KainosBandPlanSpans(rx, W); } catch { return; }
            if (spans == null || spans.Count == 0) return;
            float y1 = nVerticalShift + H, y0 = y1 - 20;

            // the privileges: the band's colour (gold all modes, ice CW and data, violet CW only, red out of privileges, grey
            // band edges only), see-through, with a solid top edge
            foreach (KeyValuePair<float[], KainosBandPlan.Kind> sp in spans)
            {
                Color c = bandPlanColour(sp.Value);
                SharpDX.Direct2D1.Brush fill = getDXBrushForColour(c, 60), edge = getDXBrushForColour(c, 230);
                if (fill == null || edge == null) continue;
                _d2dRenderTarget.FillRectangle(new RawRectangleF(sp.Key[0], y0, sp.Key[1], y1), fill);
                _d2dRenderTarget.FillRectangle(new RawRectangleF(sp.Key[0], y0, sp.Key[1], y0 + 2), edge);
            }

            // what each part of the band is used for: a divider where it starts, and its name in white ("OUT OF PRIVILEGES"
            // added where it's outside the privileges), the longest wording that fits
            SharpDX.Direct2D1.Brush ink = getDXBrushForColour(Color.FromArgb(0xe6, 0xee, 0xf6), 235), divider = getDXBrushForColour(Color.White, 110);
            List<Tuple<float, float, string, bool>> uses = null;
            try { uses = console.KainosBandUseSpans(rx, W); } catch { }
            if (uses != null && ink != null && divider != null)
                foreach (Tuple<float, float, string, bool> u in uses)
                {
                    float x0 = Math.Max(0, u.Item1), x1 = Math.Min(W, u.Item2);
                    if (u.Item1 >= 0) drawLineDX2D(divider, u.Item1 + 0.5f, y0, u.Item1 + 0.5f, y1, 1f);
                    string shortName = bandPlanShort(u.Item3);
                    string[] text = u.Item4 ? new[] { u.Item3 + " · OUT OF PRIVILEGES", "OUT OF PRIVILEGES", shortName + " · OUT", shortName } : new[] { u.Item3, shortName };
                    foreach (string t in text)
                    {
                        SizeF sz = measureStringDX2D(t, fontDX2d_font9b, cacheStringLength: true);
                        if (sz.Width + 10 > x1 - x0) continue;
                        float lx = x0 + (x1 - x0 - sz.Width) / 2, ly = y0 + 2 + (y1 - y0 - 2 - sz.Height) / 2;
                        _d2dRenderTarget.DrawText(t, fontDX2d_font9b, new RawRectangleF(lx, ly, lx + sz.Width + 4, ly + sz.Height + 2), ink, DrawTextOptions.None);
                        break;
                    }
                }

            // the popular spot frequencies (FT8, FT4, WSPR, PSK31, SSTV, AM, QRP): a tick and a tag just above the band
            // (a tag that would run into the one before is left out)
            List<KeyValuePair<float, string>> spots = null;
            try { spots = console.KainosBandSpots(rx, W); } catch { }
            SharpDX.Direct2D1.Brush tag = getDXBrushForColour(Color.FromArgb(0x7f, 0xb0, 0xcc), 240);
            if (spots != null && tag != null)
            {
                float lastRight = -1000;
                foreach (KeyValuePair<float, string> sp in spots)
                {
                    drawLineDX2D(tag, sp.Key, y0 - 7, sp.Key, y0, 1.5f);
                    SizeF sz = measureStringDX2D(sp.Value, fontDX2d_font9b, cacheStringLength: true);
                    float lx = sp.Key - sz.Width / 2;
                    if (lx < lastRight + 4) continue;
                    _d2dRenderTarget.DrawText(sp.Value, fontDX2d_font9b, new RawRectangleF(lx, y0 - 8 - sz.Height, lx + sz.Width + 4, y0 - 6), tag, DrawTextOptions.None);
                    lastRight = lx + sz.Width;
                }
            }
        }

        private static Color bandPlanColour(KainosBandPlan.Kind k)
        {
            switch (k)
            {
                case KainosBandPlan.Kind.AllModes: return Color.FromArgb(0xd4, 0xad, 0x6a);     // Kainos gold
                case KainosBandPlan.Kind.CwData: return Color.FromArgb(0x7f, 0xb0, 0xcc);       // Kainos ice
                case KainosBandPlan.Kind.CwOnly: return Color.FromArgb(0x9a, 0x86, 0xd8);       // Kainos violet
                case KainosBandPlan.Kind.NotYours: return Color.FromArgb(0xc0, 0x40, 0x40);
                default: return Color.FromArgb(0x60, 0x70, 0x80);
            }
        }

        private static string bandPlanShort(string name)
        {
            switch (name)
            {
                case "DIGITAL": return "DIGI";
                case "BEACONS": return "BCN";
                case "SATELLITE": return "SAT";
                case "CW / DIGITAL": return "CW/DIGI";
                case "CW / BEACONS": return "CW/BCN";
                case "DIGITAL / OTHER": return "DIGI";
                case "FM / OTHER": return "FM";
                default: return name;
            }
        }

        // ---- the 3D stacked-trace panadapter (AetherSDR's) ----
        //
        // Behind the live trace, the last few seconds of traces stacked back into the distance: each older one up and
        // to the right a step and dimmer, filled with the background so nearer traces hide the ones behind them.
        // Speed: a trace is turned into a Direct2D geometry once, when it's taken (Rate a second, not every frame),
        // and the whole stack is drawn then into an offscreen image; each frame only pastes that image (Direct2D
        // re-tessellates filled geometries on the CPU every time they're drawn, so drawing them every frame cost
        // about a third of the CPU). Points are taken every
        // third pixel, lightly smoothed (peaks kept). The history is cleared when the span, size, scale or TX/RX changes,
        // since the old traces no longer line up.

        public static bool Kainos3D = false;
        public static int Kainos3DRate = 10;            // traces taken a second
        public static float Kainos3DHeight = 0.35f;     // how far up the stack reaches, as part of the panadapter's height
        public static bool Kainos3DWaterfallColours = true;     // style gradient by strength (or the style's single line colour)

        // ---- 3D panadapter styles (Mark's six, Dec 2026): a style is a backdrop, a trace gradient and a
        // ridge fill; the adjustments below are kept per style, so tuning one never spoils another.
        // Only the panadapter's own area is drawn differently: no control, meter or button changes.
        public const int Kainos3DStyleCount = 6;
        public const int Kainos3DStyleBoston = 1;
        public static readonly string[] Kainos3DStyleNames =
            { "Broadcast Blue", "Boston Spaceship", "Rainbow Ridge", "Daylight Lab", "Glacier Ice", "Ultraviolet" };
        private static int _kainos3DStyle = 0;
        public static int Kainos3DStyle
        {
            get { return _kainos3DStyle; }
            set { _kainos3DStyle = Math.Max(0, Math.Min(Kainos3DStyleCount - 1, value)); }
        }

        // per-style adjustments: depth (traces), fade (%), peak height (%), valley level (dB shift of the
        // noise floor in the stack), colour start / colour end (% of the waterfall colour range)
        public static readonly int[] Kainos3DStyleDepth = { 40, 40, 40, 32, 48, 40 };
        public static readonly int[] Kainos3DStyleFade = { 85, 70, 85, 75, 90, 85 };
        public static readonly int[] Kainos3DStylePeak = { 100, 100, 100, 100, 100, 100 };
        public static readonly int[] Kainos3DStyleValley = { 0, 0, 0, 0, 0, 0 };
        public static readonly int[] Kainos3DStyleColourStart = { 0, 0, 0, 0, 0, 0 };
        public static readonly int[] Kainos3DStyleColourEnd = { 100, 100, 100, 100, 100, 100 };

        private static int k3dClamp(int v, int lo, int hi) { return Math.Max(lo, Math.Min(hi, v)); }
        public static int Kainos3DDepth    // traces in the stack, for the style in use
        {
            get { return Kainos3DStyleDepth[_kainos3DStyle]; }
            set { Kainos3DStyleDepth[_kainos3DStyle] = k3dClamp(value, 5, 100); }
        }
        public static int Kainos3DFade
        {
            get { return Kainos3DStyleFade[_kainos3DStyle]; }
            set { Kainos3DStyleFade[_kainos3DStyle] = k3dClamp(value, 0, 100); }
        }
        public static int Kainos3DPeak
        {
            get { return Kainos3DStylePeak[_kainos3DStyle]; }
            set { Kainos3DStylePeak[_kainos3DStyle] = k3dClamp(value, 25, 250); }
        }
        public static int Kainos3DValley
        {
            get { return Kainos3DStyleValley[_kainos3DStyle]; }
            set { Kainos3DStyleValley[_kainos3DStyle] = k3dClamp(value, -30, 30); }
        }
        public static int Kainos3DColourStart
        {
            get { return Kainos3DStyleColourStart[_kainos3DStyle]; }
            set { Kainos3DStyleColourStart[_kainos3DStyle] = k3dClamp(value, 0, 90); }
        }
        public static int Kainos3DColourEnd
        {
            get { return Kainos3DStyleColourEnd[_kainos3DStyle]; }
            set { Kainos3DStyleColourEnd[_kainos3DStyle] = k3dClamp(value, 10, 100); }
        }

        // each style's trace gradient, noise floor (0) to strongest signal (1)
        private static readonly float[][] K3DStyleStopPos =
        {
            new[] { 0f, 0.35f, 0.65f, 0.85f, 1f },                                   // Broadcast Blue
            new[] { 0f, 0.35f, 0.65f, 0.85f, 1f },                                   // Boston: ice over the ship
            new[] { 0f, 2f / 9, 3f / 9, 4f / 9, 5f / 9, 7f / 9, 8f / 9, 1f },         // Rainbow Ridge (the waterfall's)
            new[] { 0f, 0.4f, 0.7f, 0.9f, 1f },                                      // Daylight Lab
            new[] { 0f, 0.4f, 0.7f, 1f },                                            // Glacier Ice
            new[] { 0f, 0.35f, 0.65f, 0.85f, 1f },                                   // Ultraviolet
        };
        private static readonly int[][][] K3DStyleStopRgb =
        {
            new[] { new[] { 10, 40, 110 }, new[] { 0, 110, 255 }, new[] { 0, 210, 255 }, new[] { 160, 240, 255 }, new[] { 255, 255, 255 } },
            new[] { new[] { 20, 60, 140 }, new[] { 0, 160, 255 }, new[] { 90, 225, 255 }, new[] { 200, 250, 255 }, new[] { 255, 255, 255 } },
            new[] { new[] { 0, 0, 120 }, new[] { 0, 0, 255 }, new[] { 0, 255, 255 }, new[] { 0, 255, 0 }, new[] { 255, 255, 0 }, new[] { 255, 0, 0 }, new[] { 255, 0, 255 }, new[] { 192, 124, 255 } },
            new[] { new[] { 30, 90, 200 }, new[] { 0, 170, 120 }, new[] { 240, 190, 0 }, new[] { 245, 110, 0 }, new[] { 220, 0, 40 } },
            new[] { new[] { 25, 70, 120 }, new[] { 70, 170, 220 }, new[] { 170, 235, 255 }, new[] { 255, 255, 255 } },
            new[] { new[] { 45, 0, 110 }, new[] { 140, 0, 255 }, new[] { 255, 0, 200 }, new[] { 255, 120, 255 }, new[] { 190, 250, 255 } },
        };
        // backdrop top, backdrop bottom, ridge fill, single line colour (when the gradient is off), fill alpha
        private static readonly int[][] K3DStyleBackdrop =
        {
            new[] { 0x0e, 0x1b, 0x29, 0x05, 0x0b, 0x13, 0x08, 0x12, 0x1d, 0x7f, 0xb0, 0xcc, 235 },
            new[] { 0x0a, 0x08, 0x14, 0x05, 0x04, 0x0a, 0x0a, 0x0d, 0x18, 0x9f, 0xdc, 0xff, 140 },
            new[] { 0x0a, 0x0a, 0x18, 0x04, 0x04, 0x0c, 0x07, 0x07, 0x12, 0x7f, 0xb0, 0xcc, 235 },
            new[] { 0xf2, 0xf6, 0xfa, 0xd8, 0xe4, 0xee, 0xe8, 0xf0, 0xf6, 0x0b, 0x4f, 0x9e, 235 },
            new[] { 0x0a, 0x1e, 0x2e, 0x05, 0x10, 0x1c, 0x08, 0x18, 0x26, 0xa8, 0xe2, 0xff, 235 },
            new[] { 0x16, 0x06, 0x2c, 0x08, 0x03, 0x16, 0x10, 0x05, 0x20, 0xd8, 0x8c, 0xff, 235 },
        };
        private static RawColor4 k3dColour(int[] rgb, int at, float alpha)
        {
            return new RawColor4(rgb[at] / 255f, rgb[at + 1] / 255f, rgb[at + 2] / 255f, alpha);
        }

        private class K3DTrace { public PathGeometry Geometry; }
        private class K3DStack
        {
            public readonly List<K3DTrace> Traces = new List<K3DTrace>();     // newest first
            public string Key = "";
            public long LastTakenMs = -100000;
            public BitmapRenderTarget Image;        // the stack drawn once per new trace, pasted every frame
            public RenderTarget ImageOwner;         // the render target it was made for (Thetis remakes its own at times)
            public SharpDX.Direct2D1.Factory GeometryFactory;
        }
        private static readonly K3DStack[] _k3d = { new K3DStack(), new K3DStack() };
        private static readonly Stopwatch _k3dClock = Stopwatch.StartNew();

        private static void k3dClear(K3DStack st)
        {
            foreach (K3DTrace t in st.Traces) t.Geometry?.Dispose();
            st.Traces.Clear();
            st.Image?.Dispose();
            st.Image = null;
            st.ImageOwner = null;
        }

        // called before the live trace is drawn (it takes the traces and redraws the stack; pasteKainos3DStack shows
        // it); data are the trace's dBm per decimated pixel
        private static void drawKainos3DStack(int rx, int W, int H, int nVerticalShift, float[] data, int nDecimatedWidth, int decimation,
                                              float fOffset, int grid_max, int grid_min, float dbmToPixel, bool local_mox)
        {
            K3DStack st = _k3d[rx == 1 ? 0 : 1];
            bool powered = console != null && console.PowerOn;      // off: nothing new is coming, so no stack
            if (!Kainos3D || !powered || _d2dRenderTarget == null || _d2dFactory == null || W <= 0 || H <= 0 || data == null)
            {
                if (st.Traces.Count > 0 || st.Image != null) k3dClear(st);
                return;
            }

            int low = rx == 1 ? rx_display_low : rx2_display_low, high = rx == 1 ? rx_display_high : rx2_display_high;
            string key = W + "/" + H + "/" + low + "/" + high + "/" + grid_max + "/" + grid_min + "/" + local_mox + "/" + decimation
                         + "/" + _kainos3DStyle + "/" + Kainos3DDepth + "/" + Kainos3DFade + "/" + Kainos3DPeak + "/" + Kainos3DValley
                         + "/" + Kainos3DColourStart + "/" + Kainos3DColourEnd + "/" + Kainos3DWaterfallColours;
            if (key != st.Key || st.GeometryFactory != _d2dFactory || (st.ImageOwner != null && st.ImageOwner != _d2dRenderTarget))
            {
                k3dClear(st);
                st.Key = key;
                st.GeometryFactory = _d2dFactory;
            }

            // take a trace now and then (in the panadapter's own coordinates, 0 at its top), and draw the stack again
            long now = _k3dClock.ElapsedMilliseconds;
            if (now - st.LastTakenMs >= 1000 / Math.Max(1, Kainos3DRate))
            {
                st.LastTakenMs = now;
                // the waterfall's levels for this receiver (its AGC levels when waterfall AGC is on): the
                // style's peak/valley shaping and colour range are measured from them
                float wfLow, wfHigh;
                if (rx == 1)
                {
                    wfHigh = waterfall_high_threshold;
                    wfLow = rx1_waterfall_agc && !m_bRX1_spectrum_thresholds ? _RX1waterfallPreviousMinValue - m_fWaterfallAGCOffsetRX1 : waterfall_low_threshold;
                }
                else
                {
                    wfHigh = rx2_waterfall_high_threshold;
                    wfLow = rx2_waterfall_agc && !m_bRX2_spectrum_thresholds ? _RX2waterfallPreviousMinValue - m_fWaterfallAGCOffsetRX2 : rx2_waterfall_low_threshold;
                }
                if (wfHigh - wfLow < 5) wfHigh = wfLow + 5;
                float peakScale = Kainos3DPeak / 100f, valleyDb = Kainos3DValley;
                PathGeometry g = new PathGeometry(_d2dFactory);
                using (GeometrySink sink = g.Open())
                {
                    sink.BeginFigure(new RawVector2(0, H), FigureBegin.Filled);
                    // a point every 3 pixels: half the average of the 5 around it (smooths the noise), half their
                    // highest (keeps the signals' peaks)
                    int step = Math.Max(1, 3 / Math.Max(1, decimation));
                    for (int i = 0; i < nDecimatedWidth; i += step)
                    {
                        float sum = 0, peak = float.MinValue;
                        int cnt = 0;
                        for (int j = Math.Max(0, i - 2); j <= Math.Min(nDecimatedWidth - 1, i + 2); j++) { sum += data[j]; if (data[j] > peak) peak = data[j]; cnt++; }
                        float v = 0.5f * (sum / cnt) + 0.5f * peak;
                        // peak height stretches the stack's signals about the noise floor; valley level
                        // lifts or drops that floor (the live trace in front is Thetis's own, untouched)
                        v = wfLow + valleyDb + (v + fOffset - wfLow) * peakScale - fOffset;
                        float y = (grid_max - (v + fOffset)) * dbmToPixel;
                        if (y > H) y = H;
                        sink.AddLine(new RawVector2(i * decimation, y));
                    }
                    sink.AddLine(new RawVector2(W, H));
                    sink.EndFigure(FigureEnd.Closed);
                    sink.Close();
                }
                st.Traces.Insert(0, new K3DTrace { Geometry = g });
                while (st.Traces.Count > Math.Max(2, Kainos3DDepth)) { st.Traces[st.Traces.Count - 1].Geometry?.Dispose(); st.Traces.RemoveAt(st.Traces.Count - 1); }
                // colour start/end: the slice of the waterfall colour range the gradient is spread over
                float cLow = wfLow + (wfHigh - wfLow) * Kainos3DColourStart / 100f;
                float cHigh = wfLow + (wfHigh - wfLow) * Math.Max(Kainos3DColourStart + 5, Kainos3DColourEnd) / 100f;
                k3dRender(st, W, H, (grid_max - cLow) * dbmToPixel, (grid_max - cHigh) * dbmToPixel);
            }
        }

        // every frame, first thing in the panadapter (before Thetis's grid, filter shading and VFO / TX lines, so
        // they stay on top of the stack, as over the live trace): paste the stack
        private static void pasteKainos3DStack(int rx, int W, int H, int nVerticalShift)
        {
            K3DStack st = _k3d[rx == 1 ? 0 : 1];
            if (console == null || !console.PowerOn) { if (st.Traces.Count > 0 || st.Image != null) k3dClear(st); return; }
            if (!Kainos3D || _d2dRenderTarget == null) return;
            if (st.Image == null || st.ImageOwner != _d2dRenderTarget) return;
            using (SharpDX.Direct2D1.Bitmap b = st.Image.Bitmap)
                _d2dRenderTarget.DrawBitmap(b, new RawRectangleF(0, nVerticalShift, W, nVerticalShift + H), 1f, BitmapInterpolationMode.NearestNeighbor);
            // the stack's fill hides the backdrop's logo: put it back over the styles that carry it
            if (_kainos3DStyle == 0 || _kainos3DStyle == 2) drawKainosBackdropLogo(W, H, nVerticalShift);
        }

        private static GradientStop[] k3dStops()
        {
            float[] pos = K3DStyleStopPos[_kainos3DStyle];
            int[][] rgb = K3DStyleStopRgb[_kainos3DStyle];
            GradientStop[] g = new GradientStop[pos.Length];
            for (int i = 0; i < g.Length; i++)
                g[i] = new GradientStop { Position = pos[i], Color = k3dColour(rgb[i], 0, 1f) };
            return g;
        }

        // draw the stack, back to front, into the offscreen image; the newest kept trace sits one step behind the live one

        private static void k3dRender(K3DStack st, int W, int H, float yLow, float yHigh)
        {
            if (st.Image == null)
            {
                st.Image = new BitmapRenderTarget(_d2dRenderTarget, CompatibleRenderTargetOptions.None, new SharpDX.Size2F(W, H));
                st.ImageOwner = _d2dRenderTarget;
            }
            BitmapRenderTarget rt = st.Image;
            // filled with the style's ridge colour (Boston's is translucent, so the ship shows through the
            // stack); with the Kainos backdrop off, Thetis's background colour as before
            int[] styleBg = K3DStyleBackdrop[_kainos3DStyle];
            SharpDX.Color4 bgc = m_cDX2_display_background_clear_colour;
            RawColor4 fillColour = KainosBackdrop && console != null && console.KainosLayout
                ? k3dColour(styleBg, 6, styleBg[12] / 255f) : new RawColor4(bgc.Red, bgc.Green, bgc.Blue, 0.92f);
            using (SolidColorBrush fill = new SolidColorBrush(rt, fillColour))
            using (SolidColorBrush line = new SolidColorBrush(rt, k3dColour(styleBg, 9, 1f)))
            using (GradientStopCollection stops = new GradientStopCollection(rt, k3dStops(), ExtendMode.Clamp))
            using (LinearGradientBrush rainbow = new LinearGradientBrush(rt, new LinearGradientBrushProperties { StartPoint = new RawVector2(0, yLow), EndPoint = new RawVector2(0, yHigh) }, stops))
            {
                rt.BeginDraw();
                rt.Clear(new RawColor4(0, 0, 0, 0));
                int n = st.Traces.Count;
                float dy = H * Kainos3DHeight / Math.Max(1, Kainos3DDepth), dx = Math.Max(1f, W * 0.0025f);
                for (int k = n - 1; k >= 0; k--)
                {
                    float depth = (k + 1) / (float)Math.Max(1, Kainos3DDepth);            // 0 near .. 1 far
                    rt.Transform = new RawMatrix3x2(1, 0, 0, 1, dx * (k + 1), -dy * (k + 1));
                    rt.FillGeometry(st.Traces[k].Geometry, fill);
                    // fading into the distance; the gradient moves with the trace (the transform applies to brushes
                    // too), so each line is coloured by its own levels
                    float fade = 1 - depth * 0.85f * (Kainos3DFade / 100f);     // the style's fade adjustment
                    if (Kainos3DWaterfallColours)
                    {
                        rainbow.Opacity = 0.85f * fade;
                        rt.DrawGeometry(st.Traces[k].Geometry, rainbow, 1f);
                    }
                    else
                    {
                        line.Color = k3dColour(styleBg, 9, 0.67f * fade);    // the style's single line colour
                        rt.DrawGeometry(st.Traces[k].Geometry, line, 1f);
                    }
                }
                rt.Transform = new RawMatrix3x2(1, 0, 0, 1, 0, 0);
                rt.EndDraw();
            }
        }

        // ---- the Kainos backdrop (AetherSDR's look): a dark navy panadapter with the Kainos logo faint behind it ----
        //
        // Drawn first in the panadapter (before the 3D stack and Thetis's grid, filter and trace), over the panadapter's
        // own area only (so in panafall it stays out of the waterfall), in Kainos layout. The logo is the splash's
        // flame and lettering, cut out by brightness so only the bright parts show, at KainosBackdropLogo opacity.

        public static bool KainosBackdrop = true;
        public static float KainosBackdropLogo = 0.12f;
        private static SharpDX.Direct2D1.Bitmap _kbLogo;
        private static RenderTarget _kbLogoOwner;

        private static System.Drawing.Bitmap kainosLogoCutout()
        {
            System.Drawing.Bitmap splash = Properties.Resources.kainos_splash;
            Rectangle crop = new Rectangle(206, 48, 308, 178);          // the flame, KAINOΣ and the tag line
            System.Drawing.Bitmap logo = new System.Drawing.Bitmap(crop.Width, crop.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            for (int y = 0; y < crop.Height; y++)
                for (int x = 0; x < crop.Width; x++)
                {
                    Color c = splash.GetPixel(crop.X + x, crop.Y + y);
                    int lum = (c.R * 299 + c.G * 587 + c.B * 114) / 1000;
                    int a = lum <= 95 ? 0 : lum >= 185 ? 255 : (lum - 95) * 255 / 90;       // only the bright logo, not the waves behind it
                    logo.SetPixel(x, y, Color.FromArgb(a, c.R, c.G, c.B));
                }
            return logo;
        }

        // the Boston Spaceship picture, made once per render target (like the logo)
        private static SharpDX.Direct2D1.Bitmap _kbShip;
        private static RenderTarget _kbShipOwner;

        private static void drawKainosShip(int W, int H, int nVerticalShift)
        {
            if (_kbShip == null || _kbShipOwner != _d2dRenderTarget)
            {
                if (_kbShip != null) { _kbShip.Dispose(); _kbShip = null; }
                try
                {
                    using (System.Drawing.Bitmap ship = Properties.Resources.kainos_boston_spaceship)
                        _kbShip = SDXBitmapFromSysBitmap(_d2dRenderTarget, ship);
                    _kbShipOwner = _d2dRenderTarget;
                }
                catch { _kbShip = null; }
            }
            if (_kbShip == null) return;
            // the whole picture, covering the panadapter (cropped, never stretched), drifting very slowly
            // so the flames feel alive; one scaled bitmap a frame, no extra cost worth measuring
            float iw = _kbShip.PixelSize.Width, ih = _kbShip.PixelSize.Height;
            float scale = Math.Max(W / iw, H / ih) * 1.06f;
            float w = iw * scale, h = ih * scale;
            double t = _k3dClock.ElapsedMilliseconds / 1000.0;
            float x = (W - w) / 2 + (float)Math.Sin(t / 14.0) * W * 0.012f;
            float y = nVerticalShift + (H - h) / 2 + (float)Math.Cos(t / 19.0) * H * 0.015f;
            _d2dRenderTarget.DrawBitmap(_kbShip, new RawRectangleF(x, y, x + w, y + h), 1f, BitmapInterpolationMode.Linear);
            // a light dark grade so grid, labels and traces stay crisp over the bright flames
            using (SolidColorBrush grade = new SolidColorBrush(_d2dRenderTarget, new RawColor4(0.02f, 0.03f, 0.06f, 0.28f)))
                _d2dRenderTarget.FillRectangle(new RawRectangleF(0, nVerticalShift, W, nVerticalShift + H), grade);
        }

        private static void drawKainosBackdrop(int W, int H, int nVerticalShift)
        {
            if (!KainosBackdrop || console == null || !console.KainosLayout || _d2dRenderTarget == null || W <= 0 || H <= 0) return;

            if (Kainos3D && _kainos3DStyle == Kainos3DStyleBoston) { drawKainosShip(W, H, nVerticalShift); return; }

            // the style's backdrop (the Kainos navy while 3D is off), a little lighter at the top
            int[] styleBg = K3DStyleBackdrop[Kainos3D ? _kainos3DStyle : 0];
            RawRectangleF r = new RawRectangleF(0, nVerticalShift, W, nVerticalShift + H);
            using (GradientStopCollection stops = new GradientStopCollection(_d2dRenderTarget, new[]
                   {
                       new GradientStop { Position = 0f, Color = k3dColour(styleBg, 0, 1f) },
                       new GradientStop { Position = 1f, Color = k3dColour(styleBg, 3, 1f) },
                   }))
            using (LinearGradientBrush bg = new LinearGradientBrush(_d2dRenderTarget, new LinearGradientBrushProperties { StartPoint = new RawVector2(0, r.Top), EndPoint = new RawVector2(0, r.Bottom) }, stops))
                _d2dRenderTarget.FillRectangle(r, bg);

            if (!Kainos3D || _kainos3DStyle == 0 || _kainos3DStyle == 2) drawKainosBackdropLogo(W, H, nVerticalShift);
        }

        // the faint logo, centred on the panadapter
        private static void drawKainosBackdropLogo(int W, int H, int nVerticalShift)
        {
            if (!KainosBackdrop || console == null || !console.KainosLayout || _d2dRenderTarget == null || W <= 0 || H <= 0) return;
            // the logo, made once per render target (Thetis remakes its render target at times)
            if (_kbLogo == null || _kbLogoOwner != _d2dRenderTarget)
            {
                if (_kbLogo != null) { _kbLogo.Dispose(); _kbLogo = null; }
                try
                {
                    using (System.Drawing.Bitmap logo = kainosLogoCutout())
                        _kbLogo = SDXBitmapFromSysBitmap(_d2dRenderTarget, logo);
                    _kbLogoOwner = _d2dRenderTarget;
                }
                catch { _kbLogo = null; }
            }
            if (_kbLogo == null || KainosBackdropLogo <= 0) return;

            // centred, about half the panadapter's height (and never wider than half its width)
            float lw = _kbLogo.PixelSize.Width, lh = _kbLogo.PixelSize.Height;
            float h = H * 0.5f, w = h * lw / lh;
            if (w > W * 0.5f) { w = W * 0.5f; h = w * lh / lw; }
            float x = (W - w) / 2, y = nVerticalShift + (H - h) / 2;
            _d2dRenderTarget.DrawBitmap(_kbLogo, new RawRectangleF(x, y, x + w, y + h), KainosBackdropLogo, BitmapInterpolationMode.Linear);
        }

        // ---- DirectX: start the drawing again after the graphics device was lost (GitHub #130) ----
        // Thetis shuts the DirectX display down for good when Present or EndDraw fails (the device was removed or
        // reset: a driver update or crash, a monitor waking or moving between graphics cards, a touch screen on
        // another adapter), so the panadapter and waterfall stay blank until a restart. Kainos builds it again from
        // scratch instead, a couple of seconds later, up to 3 times a minute; only after that does Thetis's message show.
        private static bool _kainosDxRecovering;
        private static readonly Queue<DateTime> _kainosDxRecoveries = new Queue<DateTime>();
        private const int KainosDxRecoveriesPerMinute = 3;

        // the render loop's failure: true if a restart is on its way (nothing to show), false to report it as Thetis did
        private static bool kainosDxRecover(Exception e)
        {
            try
            {
                if (console == null || console.IsDisposed || !console.IsHandleCreated) return false;
                DateTime now = DateTime.Now;
                lock (_kainosDxRecoveries)
                {
                    while (_kainosDxRecoveries.Count > 0 && (now - _kainosDxRecoveries.Peek()).TotalSeconds > 60) _kainosDxRecoveries.Dequeue();
                    if (_kainosDxRecoveries.Count >= KainosDxRecoveriesPerMinute) { kainosDxLog("gave up (" + KainosDxRecoveriesPerMinute + " restarts in a minute)", e); return false; }
                    _kainosDxRecoveries.Enqueue(now);
                }
                kainosDxLog("display lost, starting it again", e);
                kainosDxTry(1, 2000);
                return true;
            }
            catch { return false; }
        }

        // GitHub #136: the first restart, 2 s after the loss, could be refused with E_ACCESSDENIED: the lost swap chain
        // still belonged to the panadapter's window, and a window has only one. So a refused restart is tried again on
        // a fresh window (its handle made again: the old swap chain stays with the old one), then once more, 10 s on.
        private const int KainosDxTries = 3;

        private static void kainosDxTry(int attempt, int delayMs)
        {
            System.Threading.Tasks.Task.Delay(delayMs).ContinueWith(_ =>
            {
                try
                {
                    if (console == null || console.IsDisposed) return;
                    console.BeginInvoke(new Action(() => kainosDxStart(attempt)));
                }
                catch { }
            });
        }

        private static void kainosDxStart(int attempt)
        {
            if (_bDX2Setup) return;     // started meanwhile (a layout change or a Setup change starts it too)
            // anything released but not yet freed (COM objects left to the garbage collector) goes now
            GC.Collect();
            GC.WaitForPendingFinalizers();
            if (attempt >= 2) kainosDxFreshWindow();
            _kainosDxRecovering = true;
            try { if (!kainosDxTestFail(attempt)) initDX2D(SharpDX.Direct3D.DriverType.Hardware, _display_adaptor); }
            finally { _kainosDxRecovering = false; }
            if (_bDX2Setup) { kainosDxLog("display started again" + (attempt > 1 ? " (try " + attempt + ")" : ""), null); return; }
            if (attempt < KainosDxTries)
            {
                kainosDxLog("display not started on try " + attempt + ", trying again" + (attempt == 1 ? " on a fresh window" : " in 10 s"), null);
                kainosDxTry(attempt + 1, attempt == 1 ? 500 : 10000);
                return;
            }
            kainosDxLog("display could not be started again", null);
            try
            {
                System.Windows.Forms.MessageBox.Show("The panadapter's DirectX drawing stopped (the graphics device was lost) and couldn't be started again." +
                    Environment.NewLine + Environment.NewLine + "Restart Kainos to have it back. KainosErrors.txt has the details.",
                    "Kainos DirectX", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Exclamation, System.Windows.Forms.MessageBoxDefaultButton.Button1, Common.MB_TOPMOST);
            }
            catch { }
        }

        // the panadapter's window made again (same control, new handle), so no old swap chain is tied to it
        private static void kainosDxFreshWindow()
        {
            try
            {
                System.Windows.Forms.Control t = displayTarget;
                if (t == null || t.IsDisposed || !t.IsHandleCreated) return;
                typeof(System.Windows.Forms.Control).GetMethod("RecreateHandle", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(t, null);
            }
            catch (Exception ex) { kainosDxLog("fresh window failed", ex); }
        }

        // testing only (KAINOS_DX_TEST in the environment): Ctrl+Alt+Shift+F12 on the console drops the display as a lost
        // device does; KAINOS_DX_TEST=2 also makes the first try fail, to go through the fresh window
        internal static readonly string KainosDxTest = Environment.GetEnvironmentVariable("KAINOS_DX_TEST");

        internal static void KainosDxTestLose()
        {
            if (string.IsNullOrEmpty(KainosDxTest)) return;
            if (!_bDX2Setup) { kainosDxLog("test: DirectX not running", null); return; }
            ShutdownDX2D();
            if (!kainosDxRecover(new Exception("test: KAINOS_DX_TEST"))) kainosDxLog("test: no restart", null);
        }

        // KAINOS_DX_TEST with 'auto' in it: a loss 25 s after start-up and another 30 s later, with no key to press
        internal static void KainosDxTestArm()
        {
            if (KainosDxTest == null || !KainosDxTest.Contains("auto")) return;
            kainosDxLog("test: armed (" + KainosDxTest + ")", null);
            foreach (int ms in new[] { 25000, 55000 })
                System.Threading.Tasks.Task.Delay(ms).ContinueWith(_ =>
                {
                    try { if (console != null && !console.IsDisposed) console.BeginInvoke(new Action(KainosDxTestLose)); } catch { }
                });
        }

        private static bool kainosDxTestFail(int attempt)
        {
            if (KainosDxTest != null && KainosDxTest.StartsWith("2") && attempt == 1) { kainosDxLog("test: try 1 refused", null); return true; }
            return false;
        }

        private static void kainosDxLog(string what, Exception e)
        {
            try
            {
                System.IO.File.AppendAllText(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OpenHPSDR", "Kainos-x64", "KainosErrors.txt"),
                    DateTime.Now.ToString("u") + "  DirectX " + what + (e != null ? ": " + e.Message.Replace('\r', ' ').Replace('\n', ' ') : "") + Environment.NewLine);
            }
            catch { }
        }
    }
}
