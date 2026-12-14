using System;

namespace AeroTrain
{
    [Serializable]
    public struct DifficultyProfile
    {
        public double reaction, concurrentTasks, unpredictability, disturbances, errorConsequences, supportDemand;

        public static DifficultyProfile EqualWeights => new()
        {
            reaction = 1d / 6, concurrentTasks = 1d / 6, unpredictability = 1d / 6,
            disturbances = 1d / 6, errorConsequences = 1d / 6, supportDemand = 1d / 6
        };

        public readonly double Index(DifficultyProfile weights)
        {
            Validate();
            weights.Validate();
            double sum = weights.reaction + weights.concurrentTasks + weights.unpredictability +
                weights.disturbances + weights.errorConsequences + weights.supportDemand;
            if (Math.Abs(sum - 1) > .00001) throw new ArgumentException("Difficulty weights must sum to one.", nameof(weights));
            return (reaction * weights.reaction + concurrentTasks * weights.concurrentTasks +
                unpredictability * weights.unpredictability + disturbances * weights.disturbances +
                errorConsequences * weights.errorConsequences + supportDemand * weights.supportDemand) / sum;
        }

        readonly void Validate()
        {
            EnergyParameters.Check(reaction, 0, 1, nameof(reaction));
            EnergyParameters.Check(concurrentTasks, 0, 1, nameof(concurrentTasks));
            EnergyParameters.Check(unpredictability, 0, 1, nameof(unpredictability));
            EnergyParameters.Check(disturbances, 0, 1, nameof(disturbances));
            EnergyParameters.Check(errorConsequences, 0, 1, nameof(errorConsequences));
            EnergyParameters.Check(supportDemand, 0, 1, nameof(supportDemand));
        }
    }
}
