using System;
using UnityEngine;

namespace AeroTrain
{
    [Serializable]
    public struct MissionPoint
    {
        public ObjectiveTrigger trigger;
        public string sceneObject;
        public string observation;
        public Vector3 alternateOffset;
    }

    [Serializable]
    public struct ObjectiveOutcome
    {
        public string id, label;
        public bool completed, initialError, corrected;
    }
}
