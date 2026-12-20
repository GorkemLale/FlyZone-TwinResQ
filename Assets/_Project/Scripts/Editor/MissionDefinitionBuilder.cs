using FlyZone.Missions;
using UnityEditor;
using UnityEngine;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Idempotent builder for <c>Data/Missions/Training_01.asset</c>: take off, hover, the four TrainingField
    /// gates in order, then land on the pad. Values come from <see cref="TrainingFieldLayout"/>, so a rerun gives
    /// the same asset.
    /// </summary>
    public static class MissionDefinitionBuilder
    {
        public const string Training01Path = "Assets/_Project/Data/Missions/Training_01.asset";

        public const float TakeoffAltitude = 1.0f;
        public const float HoverMinAltitude = 1.0f;
        public const float HoverSeconds = 3f;
        public const float TimeLimitSeconds = 240f;
        public const float ParTimeSeconds = 90f;

        public const string Search01Path = "Assets/_Project/Data/Missions/Search_01.asset";
        public const float SearchTakeoffAltitude = 2f;
        public const float SearchTimeLimitSeconds = 420f; // TODO(human): tune
        public const float SearchParTimeSeconds = 180f; // TODO(human): tune

        /// <summary>Search and rescue: take off, find everybody with the camera, land. A safe distance from people counts most.</summary>
        public static MissionDefinition LoadOrBuildSearch() => BuildSearchAtPath(Search01Path);

        internal static MissionDefinition BuildSearchAtPath(string assetPath)
        {
            MissionDefinition mission = LoadOrCreate(assetPath);
            mission.Configure("Search and rescue", new[]
                {
                    ObjectiveDefinition.Takeoff(SearchTakeoffAltitude),
                    ObjectiveDefinition.FindPeople(SearchMissionBuilder.PeopleCount),
                    ObjectiveDefinition.Land(),
                }, SearchTimeLimitSeconds, SearchParTimeSeconds, new ScoreWeights(0.35f, 0f, 0.25f, 0.4f),
                TrainingFieldLayout.LandingPadPosition, TrainingFieldLayout.LandingPadSize * 0.5f);
            EditorUtility.SetDirty(mission);
            AssetDatabase.SaveAssetIfDirty(mission);
            return mission;
        }

        private static MissionDefinition LoadOrCreate(string assetPath)
        {
            var mission = AssetDatabase.LoadAssetAtPath<MissionDefinition>(assetPath);
            if (mission != null) return mission;
            SceneBuilderUtility.EnsureFolderFor(assetPath);
            mission = ScriptableObject.CreateInstance<MissionDefinition>();
            AssetDatabase.CreateAsset(mission, assetPath);
            return mission;
        }

        [MenuItem("FlyZone/Build/Training Mission")]
        public static void Build() => BuildAtPath(Training01Path);

        public static MissionDefinition LoadOrBuild() => BuildAtPath(Training01Path);

        internal static MissionDefinition BuildAtPath(string assetPath)
        {
            MissionDefinition mission = LoadOrCreate(assetPath);

            int gateCount = TrainingFieldLayout.Gates.Length;
            var steps = new ObjectiveDefinition[gateCount + 3];
            steps[0] = ObjectiveDefinition.Takeoff(TakeoffAltitude);
            steps[1] = ObjectiveDefinition.Hover(HoverMinAltitude, HoverSeconds);
            for (int i = 0; i < gateCount; i++) steps[2 + i] = ObjectiveDefinition.Gate(i);
            steps[gateCount + 2] = ObjectiveDefinition.Land();

            mission.Configure("Training flight 1", steps, TimeLimitSeconds, ParTimeSeconds,
                new ScoreWeights(0.3f, 0.3f, 0.4f), TrainingFieldLayout.LandingPadPosition,
                TrainingFieldLayout.LandingPadSize * 0.5f);
            EditorUtility.SetDirty(mission);
            AssetDatabase.SaveAssetIfDirty(mission);
            return mission;
        }
    }
}
