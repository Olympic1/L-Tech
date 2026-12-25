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

using KSP.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LtScience.Modules.Camera;

/// <summary>
/// Black bars beside the picture while looking through a camera, like the viewfinder of a real camera: what is between them is on the picture.
/// Two black images at the bottom of the canvas of the part menus, so the part menus stay on top of them.
/// </summary>
internal static class ViewfinderBars
{
    // The bars; null until they are needed, and again after their canvas is destroyed
    private static GameObject _left;
    private static GameObject _right;

    /// <summary>
    /// Bars for a picture of this aspect ratio (width / height, 1 for square film)
    /// </summary>
    /// <param name="aspect">The aspect ratio</param>
    internal static void Show(float aspect)
    {
        UIMasterController ui = UIMasterController.Instance;

        if (ui == null || ui.actionCanvas == null)
            return;

        // Share of the screen width each bar covers
        float bar = (1f - aspect * Screen.height / Screen.width) / 2f;

        if (bar <= 0f)
        {
            Hide();
            return;
        }

        if (_left == null)
            _left = MakeBar(ui.actionCanvas, "LTech viewfinder left");

        if (_right == null)
            _right = MakeBar(ui.actionCanvas, "LTech viewfinder right");

        Place(_left, 0f, bar);
        Place(_right, 1f - bar, 1f);
    }

    /// <summary>
    /// Hides the black bars
    /// </summary>
    internal static void Hide()
    {
        if (_left != null)
            _left.SetActive(false);

        if (_right != null)
            _right.SetActive(false);
    }

    /// <summary>
    /// A black bar on the canvas, hidden until Show places it
    /// </summary>
    /// <param name="canvas">The canvas it belongs to</param>
    /// <param name="name">The name of the object</param>
    /// <returns>The bar</returns>
    private static GameObject MakeBar(Canvas canvas, string name)
    {
        GameObject bar = new(name, typeof(RectTransform), typeof(Image));
        bar.transform.SetParent(canvas.transform, false);

        Image image = bar.GetComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = false;

        return bar;
    }

    /// <summary>
    /// Full height, from one share of the screen width to another; first in the canvas, so everything else is drawn over it
    /// </summary>
    /// <param name="bar">The bar</param>
    /// <param name="from">Its left side, as a share of the screen width</param>
    /// <param name="to">Its right side, as a share of the screen width</param>
    private static void Place(GameObject bar, float from, float to)
    {
        RectTransform rect = (RectTransform)bar.transform;
        rect.anchorMin = new Vector2(from, 0f);
        rect.anchorMax = new Vector2(to, 1f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.SetAsFirstSibling();
        bar.SetActive(true);
    }
}