using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CutiePie.Core.Editor.PlayModeScenarios
{
    /// <summary>
    /// Deneysel ekran görüntüsü: Overlay Canvas'lar kısa süreliğine kameraya bağlanıp RenderTexture'a çizilir
    /// (batchmode'da ScreenCapture güvenilir değildir). Gerçek Overlay çiziminin birebiri değildir.
    /// Yalnızca CUTIEPIE_SMOKE_SHOTS ortam değişkeni bir klasör gösteriyorsa ve grafik aygıtı varsa çalışır; testi düşürmez.
    /// Boyutlar: 1920x1080, 2400x1080 ve 2400x1080 + 100 px sol çentik taklidi (SafeArea.SimulateInsets; dosya adı _sol100).
    /// </summary>
    public static class SmokeScreenshots
    {
        private const string FolderVariable = "CUTIEPIE_SMOKE_SHOTS";

        // Dünyadaki sprite'lar arayüzün üstüne çıkmasın.
        private const int SortingShift = 10000;

        private struct Variant
        {
            public Vector2Int Size;
            public float LeftNotch;
            public string Suffix;
        }

        private static readonly Variant[] Variants =
        {
            new Variant { Size = new Vector2Int(1920, 1080), Suffix = string.Empty },
            new Variant { Size = new Vector2Int(2400, 1080), Suffix = string.Empty },
            new Variant { Size = new Vector2Int(2400, 1080), LeftNotch = 100f, Suffix = "_sol100" }
        };

        private struct SavedCanvas
        {
            public Canvas Canvas;
            public bool WasOverlay;
            public Camera Camera;
            public float Plane;
            public int Order;
        }

        public static IEnumerator Capture(string name)
        {
            string folder = Environment.GetEnvironmentVariable(FolderVariable);
            if (string.IsNullOrEmpty(folder) || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                yield break;
            }

            foreach (Variant variant in Variants)
            {
                Vector2Int size = variant.Size;
                if (variant.LeftNotch > 0f)
                {
                    SafeArea.SimulateInsets(variant.LeftNotch, 0f);
                }

                try
                {
                    yield return CaptureSize(Path.Combine(folder, $"{name}_{size.x}x{size.y}{variant.Suffix}.png"), size);
                }
                finally
                {
                    SafeArea.StopSimulating();
                }
            }
        }

        private static IEnumerator CaptureSize(string path, Vector2Int size)
        {
            var texture = new RenderTexture(size.x, size.y, 24);
            var cameraObject = new GameObject("SmokeCamera");
            Camera camera = cameraObject.AddComponent<Camera>();
            if (Camera.main != null)
            {
                camera.CopyFrom(Camera.main);
                cameraObject.transform.SetPositionAndRotation(Camera.main.transform.position, Camera.main.transform.rotation);
            }
            else
            {
                camera.orthographic = true;
                camera.clearFlags = CameraClearFlags.SolidColor;
            }

            camera.cullingMask = ~0;
            camera.targetTexture = texture;
            camera.ResetAspect();

            List<SavedCanvas> saved = AttachCanvases(camera);

            // CanvasScaler ve yerleşim yeni boyuta uysun.
            for (int i = 0; i < 4; i++)
            {
                yield return null;
            }

            try
            {
                Render(camera, texture, path);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SmokeScreenshots] {path}: {e.Message}");
            }

            saved.ForEach(Restore);
            camera.targetTexture = null;
            Object.Destroy(cameraObject);
            texture.Release();
            Object.Destroy(texture);
            for (int i = 0; i < 3; i++)
            {
                yield return null;
            }
        }

        private static List<SavedCanvas> AttachCanvases(Camera camera)
        {
            var saved = new List<SavedCanvas>();
            foreach (Canvas canvas in Object.FindObjectsOfType<Canvas>(true))
            {
                bool overlay = canvas.isRootCanvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay;
                if (!overlay && !canvas.overrideSorting)
                {
                    continue;
                }

                saved.Add(new SavedCanvas
                {
                    Canvas = canvas,
                    WasOverlay = overlay,
                    Camera = canvas.worldCamera,
                    Plane = canvas.planeDistance,
                    Order = canvas.sortingOrder
                });
                canvas.sortingOrder += SortingShift;
                if (overlay)
                {
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera;
                    canvas.planeDistance = camera.nearClipPlane + 1f;
                }
            }

            return saved;
        }

        private static void Restore(SavedCanvas item)
        {
            if (item.Canvas == null)
            {
                return;
            }

            item.Canvas.sortingOrder = item.Order;
            if (item.WasOverlay)
            {
                item.Canvas.planeDistance = item.Plane;
                item.Canvas.worldCamera = item.Camera;
                item.Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
        }

        private static void Render(Camera camera, RenderTexture texture, string path)
        {
            Canvas.ForceUpdateCanvases();
            camera.Render();

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = texture;
            var image = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0f, 0f, texture.width, texture.height), 0, 0);
            image.Apply();
            RenderTexture.active = previous;

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, image.EncodeToPNG());
            Object.Destroy(image);
        }
    }
}
