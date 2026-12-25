/*
 * L-Tech Scientific Industries Continued
 * Copyright © 2015-2026, Arne Peirs (Olympic1)
 * Copyright © 2016-2026, Jonathan Bayer (linuxgurugamer)
 *
 * Kerbal Space Program is Copyright © 2011-2022 Squad. See https://kerbalspaceprogram.com/.
 * This project is in no way associated with nor endorsed by Squad.
 *
 * This file is part of Olympic1's L-Tech (Continued). Original author of L-Tech is 'ludsoe' on the KSP Forums.
 * This file was not part of the original L-Tech but was written by Arne Peirs.
 * Copyright © 2015-2026, Arne Peirs (Olympic1)
 *
 * Continues to be licensed under the MIT License.
 * See <https://opensource.org/licenses/MIT> for full details.
 */

using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using KSP.Localization;
using LtScience.Utilities;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace LtScience.Modules.Camera;

/// <remarks>
/// Taking the screenshot and giving it the look of the film or filter
/// </remarks>
internal partial class HullCamera
{
    /// <summary>
    /// Starts taking a picture (LateUpdate continues it), if there is film when needed (free with the Infinite Propellant cheat)
    /// </summary>
    private void BeginPic()
    {
        if (!CanObserve(out string reason))
        {
            Utils.DisplayScreenMsg(reason);
            return;
        }

        string filmResource = HasFilms ? film : DefaultFilm;

        if (usesFilm && !Utils.IsFreeResource(filmResource) && part.RequestResource(filmResource, 1f, ResourceFlowMode.NO_FLOW) < 1)
        {
            Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_002"));
            return;
        }

        if (ecPerPicture > 0f)
        {
            double charge = part.RequestResource(PartResourceLibrary.ElectricityHashcode, (double)ecPerPicture);

            if (charge < ecPerPicture * 0.999)
            {
                part.RequestResource(PartResourceLibrary.ElectricityHashcode, -charge);
                Utils.DisplayScreenMsg(Localizer.Format("#autoLOC_LTech_Hullcam_NoCharge", ecPerPicture.ToString("0.##", CultureInfo.CurrentCulture)));
                return;
            }
        }

        // No viewfinder bars on the screenshot
        ViewfinderBars.Hide();
        _takingPic = true;
        _tookPic = false;
        _timer = 0;
    }

    /// <summary>
    /// Takes the picture: what is in it counts for the science; it is saved as a screenshot named after its date and subject
    /// (with the UI hidden if that setting is on) unless saving pictures is off
    /// </summary>
    private void TakeScreenshot()
    {
        // What is in the picture, now that it is taken
        _shot = Compose();
        AddContractSubjects(_shot);
        _tookPic = true;

        if (!Settings.SavePictures)
            return;

        // Whole multiple of the screen size, at least 1x
        int resolution = Math.Max(1, Mathf.RoundToInt(Settings.Resolution));

        // Check if the folder exists
        if (!Directory.Exists(_folder))
        {
            try
            {
                Directory.CreateDirectory(_folder);
            }
            catch (Exception ex)
            {
                Log.Error($"HullCamera.TakeScreenshot. Error: {ex}");
                return;
            }
        }

        // Date and time first, so sorted by name the pictures stand in the order they were taken; then the subject
        string sName = DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture);

        if (_shot.Composition > 0)
            sName += $" {_shot.Name}";

        sName = string.Concat(sName.Split(Path.GetInvalidFileNameChars()));
        string pngName = $"{Path.GetFullPath(_folder)}{sName}.png";

        for (int n = 2; File.Exists(pngName); n++)
            pngName = $"{Path.GetFullPath(_folder)}{sName} ({n}).png";

        if (Settings.HideUiOnScreenshot)
        {
            GameEvents.onHideUI.Fire();
            _uiHidden = true;
        }

        Log.Debug("Screenshot: " + pngName);
        StartCoroutine(Capture(pngName, resolution, PictureAspect, usesFilm, PictureTone));
    }

    /// <summary>
    /// Color, black and white or sepia: from the film, or the filter of the digital camera
    /// </summary>
    private string PictureTone => usesFilm ? (IsSurvey ? ToneInfrared : HasFilms && film == BlackWhiteFilm ? ToneBlackWhite : ToneColor) : HasFilters ? filter : ToneColor;

    /// <summary>
    /// Width / height of the picture: square film, 3:2 for the digital camera, 0 for the whole screen
    /// </summary>
    private float PictureAspect => HasLenses ? 1f : HasZoom ? DigitalAspect : 0f;

    /// <summary>
    /// Captures the screen at the end of this frame, cut to the aspect ratio (the middle of the screen), and saves it as PNG.
    /// Black and white or sepia from the tone.
    /// Film gets its look: color a little more saturated or black and white with a little more contrast, both with a vignette and grain.
    /// Cutting, the tone and encoding run off the main thread: a large screenshot takes a while.
    /// </summary>
    /// <param name="pngName">The full path of the file</param>
    /// <param name="resolution">The size, as a multiple of the screen size</param>
    /// <param name="aspect">Width / height of the picture, 0 for the whole screen</param>
    /// <param name="filmLook">True to give it the look of film</param>
    /// <param name="tone">The tone: color, bw, sepia or ir</param>
    /// <returns>The coroutine</returns>
    private static IEnumerator Capture(string pngName, int resolution, float aspect, bool filmLook, string tone)
    {
        yield return new WaitForEndOfFrame();

        Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture(resolution);
        int width = tex.width;
        int height = tex.height;
        Color32[] pixels = tex.GetPixels32();
        Destroy(tex);

        int outWidth = aspect > 0f ? Math.Min(width, Mathf.RoundToInt(height * aspect)) : width;
        int outHeight = aspect > 0f ? Math.Min(height, Mathf.RoundToInt(width / aspect)) : height;
        int x0 = (width - outWidth) / 2;
        int y0 = (height - outHeight) / 2;

        Task.Run(() =>
        {
            try
            {
                // Opaque: the screen's alpha is not meant for the picture
                byte[] rgba = new byte[outWidth * outHeight * 4];
                System.Random random = new();
                double cx = (outWidth - 1) / 2.0;
                double cy = (outHeight - 1) / 2.0;
                double corner = cx * cx + cy * cy;

                for (int y = 0; y < outHeight; y++)
                {
                    for (int x = 0; x < outWidth; x++)
                    {
                        Color32 c = pixels[(y0 + y) * width + x0 + x];
                        float r = c.r;
                        float g = c.g;
                        float b = c.b;

                        float luma = 0.2126f * r + 0.7152f * g + 0.0722f * b;

                        if (tone == ToneBlackWhite)
                        {
                            r = g = b = filmLook ? (luma - 128f) * BlackWhiteContrast + 128f : luma;
                        }
                        else if (tone == ToneSepia)
                        {
                            float sr = 0.393f * r + 0.769f * g + 0.189f * b;
                            float sg = 0.349f * r + 0.686f * g + 0.168f * b;
                            float sb = 0.272f * r + 0.534f * g + 0.131f * b;

                            r = sr;
                            g = sg;
                            b = sb;
                        }
                        else if (tone == ToneInfrared)
                        {
                            // False colors like color infrared film: infrared to red, red to green, blue stays (haze and water).
                            // Plants reflect infrared strongly: how much greener a pixel is than red and blue stands in for it,
                            // so grass turns bright red while concrete turns blue-grey and the sky stays blue.
                            float infrared = 0.7f * luma + InfraredGain * Math.Max(0f, g - (r + b) / 2f);

                            // Water reflects no infrared: where blue is above green, it turns nearly black
                            b -= InfraredWater * Math.Max(0f, b - g);
                            g = 0.75f * r;
                            r = infrared;

                            float irLuma = 0.2126f * r + 0.7152f * g + 0.0722f * b;
                            r = irLuma + (r - irLuma) * InfraredSaturation;
                            g = irLuma + (g - irLuma) * InfraredSaturation;
                            b = irLuma + (b - irLuma) * InfraredSaturation;
                        }
                        else if (filmLook)
                        {
                            r = luma + (r - luma) * ColorSaturation;
                            g = luma + (g - luma) * ColorSaturation;
                            b = luma + (b - luma) * ColorSaturation;
                        }

                        if (filmLook)
                        {
                            // Darker toward the corners, and the same grain on all three colors
                            double dx = x - cx;
                            double dy = y - cy;
                            float light = (float)(1.0 - Vignette * (dx * dx + dy * dy) / corner);
                            float grain = (float)((random.NextDouble() * 2.0 - 1.0) * Grain);

                            r = r * light + grain;
                            g = g * light + grain;
                            b = b * light + grain;
                        }

                        int i = (y * outWidth + x) * 4;

                        rgba[i] = ToByte(r);
                        rgba[i + 1] = ToByte(g);
                        rgba[i + 2] = ToByte(b);
                        rgba[i + 3] = 255;
                    }
                }

                File.WriteAllBytes(pngName, ImageConversion.EncodeArrayToPNG(rgba, GraphicsFormat.R8G8B8A8_UNorm, (uint)outWidth, (uint)outHeight, (uint)(outWidth * 4)));
            }
            catch (Exception ex)
            {
                Log.Error($"HullCamera.Capture. Error: {ex}");
            }
        });
    }

    /// <summary>
    /// A color value rounded to a byte, clamped to 0..255
    /// </summary>
    /// <param name="value">The color value</param>
    /// <returns>The byte</returns>
    private static byte ToByte(float value)
    {
        return value <= 0f ? (byte)0 : value >= 255f ? (byte)255 : (byte)(value + 0.5f);
    }
}