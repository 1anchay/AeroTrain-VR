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
        void BuildPilotMap()
        {
            Plate(1190, 99, 215, 184, Ink);
            Label(region != null ? "ОТКРЫТЫЙ РЕГИОН" : "СХЕМА ПОЛИГОНА", 1203, 102, 193, 29, 15, Accent, true);
            Plate(1203, 140, 186, 126, new Color(.12f, .19f, .19f, .85f));
            Plate(1210, 146, 172, 113, new Color(.22f, .32f, .27f, .92f));
            mapDrone = MapDot("Дрон", Accent, 10);
            mapGoal = MapDot("Цель", WarningColor, 8);
            MapDot("Старт", Color.white, 7).anchoredPosition = MapPosition(home);
        }

        RectTransform MapDot(string name, Color color, int size)
        {
            var dot = Rect(page, name, 0, 0, size, size);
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
                return new Vector2(1214 + Mathf.InverseLerp(min, max, point.x) * 162,
                    -251 + Mathf.InverseLerp(min, max, point.z) * 106);
            }
            bool prototype = pilot.Site is FlightSite.Urban or FlightSite.Natural;
            float x = Mathf.InverseLerp(prototype ? 76 : -70, prototype ? 181 : 70, point.x);
            float z = Mathf.InverseLerp(-15, pilot.Industrial ? 64 : 48, point.z);
            return new Vector2(1214 + x * 162, -251 + z * 106);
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
