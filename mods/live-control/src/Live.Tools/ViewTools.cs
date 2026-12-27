using System.Collections;
using Live.Protocol;
using UnityEngine;

namespace Live.Tools
{
    public static class ViewTools
    {
        [LiveTool("screenshot", "A picture of the game's window as it is now.", Fair = true)]
        public static IEnumerator Screenshot([Arg("Its width in pixels")] int width = 1280)
        {
            yield return new WaitForEndOfFrame();
            var full = ScreenCapture.CaptureScreenshotAsTexture();
            var height = Mathf.RoundToInt((float)full.height * width / full.width);
            var target = RenderTexture.GetTemporary(width, height);
            Graphics.Blit(full, target);
            var before = RenderTexture.active;
            RenderTexture.active = target;
            var picture = new Texture2D(width, height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            picture.Apply();
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(target);
            var bytes = picture.EncodeToJPG(85);
            Object.Destroy(full);
            Object.Destroy(picture);
            yield return new Answer(new { width, height }, bytes, "image/jpeg");
        }
    }
}
