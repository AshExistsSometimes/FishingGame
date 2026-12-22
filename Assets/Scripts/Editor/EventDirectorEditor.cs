
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(EventDirector))]
public class EventDirectorEditor : Editor
{
    private SerializedProperty minimumInterval;
    private SerializedProperty maximumInterval;
    private SerializedProperty weatherEntries;

    private SerializedProperty daytimeTotal;
    private SerializedProperty nighttimeTotal;
    private SerializedProperty percentagesValid;

    private void OnEnable()
    {
        minimumInterval = serializedObject.FindProperty("MinimumWeatherInterval");
        maximumInterval = serializedObject.FindProperty("MaximumWeatherInterval");

        weatherEntries = serializedObject.FindProperty("weatherEntries");

        daytimeTotal = serializedObject.FindProperty("daytimeTotal");
        nighttimeTotal = serializedObject.FindProperty("nighttimeTotal");
        percentagesValid = serializedObject.FindProperty("percentagesValid");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.LabelField("Weather Timing", EditorStyles.boldLabel);

        EditorGUILayout.PropertyField(minimumInterval);
        EditorGUILayout.PropertyField(maximumInterval);

        EditorGUILayout.Space(10);

        EditorGUILayout.LabelField("Weather Probability", EditorStyles.boldLabel);

        EditorGUI.BeginDisabledGroup(true);

        EditorGUILayout.PropertyField(daytimeTotal, new GUIContent("Daytime Total"));
        EditorGUILayout.PropertyField(nighttimeTotal, new GUIContent("Nighttime Total"));
        EditorGUILayout.PropertyField(percentagesValid, new GUIContent("Percentages Valid"));

        EditorGUI.EndDisabledGroup();

        EditorGUILayout.Space(5);

        DrawProbabilityBar("Daytime Distribution", weatherEntries, true);
        DrawProbabilityBar("Nighttime Distribution", weatherEntries, false);

        EditorGUILayout.Space(10);

        EditorGUILayout.LabelField("Weather Entries", EditorStyles.boldLabel);

        EditorGUILayout.PropertyField(weatherEntries, true);

        serializedObject.ApplyModifiedProperties();
    }

    /// <summary>
    /// Draws a segmented probability bar for the selected time of day.
    /// </summary>
    private void DrawProbabilityBar(
        string title,
        SerializedProperty entries,
        bool daytime)
    {
        EditorGUILayout.LabelField(title, EditorStyles.miniBoldLabel);

        Rect barRect = EditorGUILayout.GetControlRect(false, 24f);

        EditorGUI.DrawRect(barRect, new Color(0.2f, 0.2f, 0.2f));

        float currentX = barRect.x;
        float remainingWidth = barRect.width;

        for (int i = 0; i < entries.arraySize; i++)
        {
            SerializedProperty entry = entries.GetArrayElementAtIndex(i);

            SerializedProperty chanceProperty =
                entry.FindPropertyRelative("TriggerChance");

            SerializedProperty nameProperty =
                entry.FindPropertyRelative("WeatherName");

            SerializedProperty availabilityProperty =
                entry.FindPropertyRelative(
                    daytime ? "CanHappenInDaytime" : "CanHappenAtNight");

            if (!availabilityProperty.boolValue)
                continue;

            float chance = Mathf.Clamp(chanceProperty.floatValue, 0f, 100f);

            if (chance <= 0f)
                continue;

            float width = Mathf.Min(
                barRect.width * chance / 100f,
                remainingWidth);

            if (width <= 0f)
                continue;

            Rect segmentRect = new Rect(
                currentX,
                barRect.y,
                width,
                barRect.height);

            Color segmentColour = Color.HSVToRGB(
                (i * 0.173f) % 1f,
                0.65f,
                0.85f);

            EditorGUI.DrawRect(segmentRect, segmentColour);

            GUIStyle labelStyle = new GUIStyle(EditorStyles.miniLabel);
            labelStyle.alignment = TextAnchor.MiddleCenter;
            labelStyle.normal.textColor = Color.white;

            string label = width > 75f
                ? nameProperty.stringValue + " " + chance.ToString("0.#") + "%"
                : chance.ToString("0.#") + "%";

            if (width > 28f)
                EditorGUI.LabelField(segmentRect, label, labelStyle);

            currentX += width;
            remainingWidth -= width;
        }

        EditorGUILayout.Space(3);
    }
}
