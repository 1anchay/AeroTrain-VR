using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace AeroTrain
{
    public sealed partial class TrainingInterface
    {
        Texture2D mapTexture;

        void BuildPilotMap()
        {
            Plate(1176, 95, 232, 261, FlightGlass);
            Label(region != null ? "РЕГИОН    /    1 км²" : "СХЕМА ПОЛИГОНА", 1190, 102, 206, 29, 15, FlightGold, true);
            if (mapTexture == null) mapTexture = DrawFlightMap();
            var map = Rect(page, "Местность", 1188, 137, 208, 208).gameObject.AddComponent<RawImage>();
            map.texture = mapTexture;
            map.raycastTarget = false;
            MapDot("Старт", Color.white, 9).anchoredPosition = MapPosition(home);
            mapDrone = MapDot("Дрон", FlightGold, 11);
            mapGoal = MapDot("Цель", Accent, 9);
        }

        Texture2D DrawFlightMap()
        {
            const int size = 208;
            var texture = new Texture2D(size, size, TextureFormat.RGB24, false);
            var colors = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Color color = new(.13f, .21f, .21f);
                if (region != null)
                {
                    var p = new Vector2(x, y) * (OpenRegionLayout.Size / (size - 1f)) + Vector2.one * OpenRegionLayout.Minimum;
                    float elevation = OpenRegionLayout.Elevation(p.x, p.y);
                    color = Color.Lerp(new Color(.18f, .29f, .24f), new Color(.50f, .55f, .38f), elevation / 38);
                    if (Mathf.Abs(p.x - OpenRegionLayout.River(p.y)) < OpenRegionLayout.HalfRiver(p.y))
                        color = new Color(.15f, .48f, .66f);
                    if (OpenRegionLayout.RoadDistance(p) < 4.4f) color = new Color(.73f, .72f, .63f);
                }
                if (x % 26 == 0 || y % 26 == 0) color = Color.Lerp(color, Color.white, .09f);
                colors[x + size * y] = color;
            }
            texture.SetPixels32(colors);
            texture.Apply(false, true);
            return texture;
        }

        RectTransform MapDot(string name, Color color, int size)
        {
            var dot = Rect(page, name, 0, 0, size, size);
            dot.pivot = Vector2.one * .5f;
            var image = dot.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return dot;
        }

        Vector2 MapPosition(Vector3 point)
        {
            if (region != null)
            {
                const int min = OpenRegionLayout.Minimum;
                const int max = min + OpenRegionLayout.Size;
                return new Vector2(1188 + Mathf.InverseLerp(min, max, point.x) * 208,
                    -345 + Mathf.InverseLerp(min, max, point.z) * 208);
            }
            bool prototype = pilot.Site is FlightSite.Urban or FlightSite.Natural;
            float x = Mathf.InverseLerp(prototype ? 76 : -70, prototype ? 181 : 70, point.x);
            float z = Mathf.InverseLerp(-15, pilot.Industrial ? 64 : 48, point.z);
            return new Vector2(1188 + x * 208, -345 + z * 208);
        }

        void UpdatePilotMap()
        {
            if (mapDrone == null) return;
            mapDrone.anchoredPosition = MapPosition(flight.transform.position);
            bool goal = flightMission.Current is PilotingGoal.Zone or PilotingGoal.Gate or PilotingGoal.Orbit or PilotingGoal.Frame or PilotingGoal.Land or PilotingGoal.Follow;
            mapGoal.gameObject.SetActive(goal && !pilot.Control);
            if (goal)
                mapGoal.anchoredPosition = MapPosition(flightMission.Current == PilotingGoal.Follow && serviceVehicle != null
                    ? serviceVehicle.position : flightMission.Focus);
        }

        void RequestPhoto()
        {
            if (flightPause || photoBusy) return;
            if (flight.Damage[DroneDamageSystem.Camera] < .22f)
            {
                SetPhotoMessage("Снимок недоступен · потерян сигнал камеры");
                return;
            }
            StartCoroutine(TakePilotPhoto());
        }

        IEnumerator TakePilotPhoto()
        {
            photoBusy = true;
            yield return new WaitForEndOfFrame();
            var output = RenderTexture.GetTemporary(960, 540, 24);
            RenderTexture previous = RenderTexture.active;
            Texture2D photo = null;
            try
            {
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = output };
                if (!RenderPipeline.SupportsRenderRequest(onboard, request))
                    throw new InvalidOperationException("Графический режим не поддерживает снимок.");
                RenderPipeline.SubmitRenderRequest(onboard, request);
                RenderTexture.active = output;
                photo = new Texture2D(output.width, output.height, TextureFormat.RGB24, false);
                photo.ReadPixels(new Rect(0, 0, output.width, output.height), 0, 0);
                string folder = InputModeManager.QaRequested && Environment.GetCommandLineArgs().Contains("--pilot-smoke")
                    ? Path.Combine(Application.persistentDataPath, "QA", "Phase14Flight", "Photos")
                    : Path.Combine(Application.persistentDataPath, "FlightPhotos");
                Directory.CreateDirectory(folder);
                string name = "photo-" + Guid.NewGuid().ToString("N") + ".jpg";
                using (var file = new FileStream(Path.Combine(folder, name), FileMode.CreateNew))
                {
                    byte[] bytes = photo.EncodeToJPG(91);
                    file.Write(bytes, 0, bytes.Length);
                }
                pilotCapture = true;
                SetPhotoMessage("Снимок сохранён");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                SetPhotoMessage("Снимок не сохранён · " + e.Message);
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(output);
                if (photo != null) Destroy(photo);
                photoBusy = false;
            }
        }

        void SetPhotoMessage(string message)
        {
            photoMessage = message;
            photoUntil = Time.unscaledTime + 2.6f;
        }
    }
}
