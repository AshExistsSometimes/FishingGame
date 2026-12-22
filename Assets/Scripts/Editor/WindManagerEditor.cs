
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(WindManager))]
public class WindManagerEditor : Editor
{
    private const float CompassSize = 180f;

    private void OnEnable()
    {
        EditorApplication.update += RepaintWhilePlaying;
    }

    private void OnDisable()
    {
        EditorApplication.update -= RepaintWhilePlaying;
    }

    private void RepaintWhilePlaying()
    {
        if (Application.isPlaying)
            Repaint();
    }

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        WindManager windManager = (WindManager)target;

        EditorGUILayout.Space(12f);
        EditorGUILayout.LabelField("Current Wind", EditorStyles.boldLabel);

        DrawCompass(windManager.WindVector2, windManager.WindAngle);

        EditorGUILayout.Space(6f);

        EditorGUILayout.LabelField(
            "Wind Strength",
            windManager.WindStrength.ToString("F2"));

        EditorGUILayout.LabelField(
            "Active Strength Range",
            $"{windManager.MinMaxWindSpeed.x:F2} - {windManager.MinMaxWindSpeed.y:F2}");

        Vector2 windVector = windManager.WindVector2;

        EditorGUILayout.LabelField(
            "Wind Vector",
            $"X: {windVector.x:F2}    Z: {windVector.y:F2}");

        EditorGUILayout.LabelField(
            "Direction Override",
            windManager.HasDirectionOverride ? "Active" : "Inactive");

        EditorGUILayout.Space(12f);
        EditorGUILayout.LabelField("Next Wind Changes", EditorStyles.boldLabel);

        EditorGUILayout.LabelField(
            "Direction",
            GetCountdownLabel(
                windManager.TimeUntilNextDirectionChange,
                windManager.IsDirectionTransitioning,
                windManager.HasDirectionOverride));

        EditorGUILayout.LabelField(
            "Strength",
            GetCountdownLabel(
                windManager.TimeUntilNextStrengthChange,
                windManager.IsStrengthTransitioning));
    }

    /// <summary>
    /// Returns a readable countdown or the current transition status.
    /// </summary>
    private string GetCountdownLabel(
        float timeRemaining,
        bool isTransitioning,
        bool isOverridden = false)
    {
        if (isOverridden)
            return "External Override";

        if (isTransitioning)
            return "Transitioning...";

        if (timeRemaining < 0f)
            return "Waiting...";

        int totalSeconds = Mathf.CeilToInt(timeRemaining);

        int hours = totalSeconds / 3600;
        int minutes = (totalSeconds % 3600) / 60;
        int seconds = totalSeconds % 60;

        if (hours > 0)
            return $"{hours:00}:{minutes:00}:{seconds:00}";

        return $"{minutes:00}:{seconds:00}";
    }

    /// <summary>
    /// Draws a compass showing the current wind direction.
    /// </summary>
    private void DrawCompass(Vector2 windVector, float windAngle)
    {
        Rect rect = GUILayoutUtility.GetRect(
            CompassSize,
            CompassSize,
            GUILayout.ExpandWidth(false));

        rect.x = (EditorGUIUtility.currentViewWidth - CompassSize) * 0.5f;

        Vector2 centre = rect.center;
        float radius = CompassSize * 0.39f;

        Handles.BeginGUI();

        Handles.color = EditorGUIUtility.isProSkin
            ? new Color(0.7f, 0.7f, 0.7f)
            : new Color(0.3f, 0.3f, 0.3f);

        Handles.DrawWireDisc(centre, Vector3.forward, radius);

        Handles.color = EditorGUIUtility.isProSkin
            ? new Color(0.4f, 0.4f, 0.4f)
            : new Color(0.65f, 0.65f, 0.65f);

        Handles.DrawLine(
            new Vector3(centre.x, centre.y - radius, 0f),
            new Vector3(centre.x, centre.y + radius, 0f));

        Handles.DrawLine(
            new Vector3(centre.x - radius, centre.y, 0f),
            new Vector3(centre.x + radius, centre.y, 0f));

        DrawCompassLabel("N", centre.x, centre.y - radius - 12f);
        DrawCompassLabel("E", centre.x + radius + 12f, centre.y);
        DrawCompassLabel("S", centre.x, centre.y + radius + 12f);
        DrawCompassLabel("W", centre.x - radius - 12f, centre.y);

        Vector2 direction;

        if (windVector.sqrMagnitude > 0.0001f)
        {
            direction = new Vector2(
                -windVector.x,
                windVector.y).normalized;
        }
        else
        {
            float radians = windAngle * Mathf.Deg2Rad;

            direction = new Vector2(
                -Mathf.Cos(radians),
                -Mathf.Sin(radians));
        }

        Vector2 tip = centre + direction * (radius * 0.78f);
        Vector2 basePoint = centre - direction * (radius * 0.2f);

        Handles.color = new Color(1f, 0.35f, 0.2f);

        Handles.DrawAAPolyLine(4f, basePoint, tip);

        Vector2 perpendicular = new Vector2(-direction.y, direction.x);
        Vector2 arrowBase = tip - direction * 13f;

        Handles.DrawAAConvexPolygon(
            tip,
            arrowBase + perpendicular * 6f,
            arrowBase - perpendicular * 6f);

        Handles.color = Color.white;
        Handles.DrawSolidDisc(centre, Vector3.forward, 3f);

        Handles.EndGUI();

        EditorGUILayout.LabelField(
            $"Direction: {Mathf.Repeat(windAngle + 180f, 360f):F1}°",
            EditorStyles.centeredGreyMiniLabel);
    }

    /// <summary>
    /// Draws a cardinal direction label around the compass.
    /// </summary>
    private void DrawCompassLabel(string label, float x, float y)
    {
        GUIStyle style = new GUIStyle(EditorStyles.boldLabel)
        {
            alignment = TextAnchor.MiddleCenter
        };

        Rect labelRect = new Rect(x - 12f, y - 10f, 24f, 20f);

        GUI.Label(labelRect, label, style);
    }
}
