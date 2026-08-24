using UnityEngine;
using System.Collections;

/// <summary>
/// Cuenta regresiva estilo Mario Kart (3, 2, 1, ¡YA!) que se ejecuta
/// automáticamente al entrar a la escena CameraTest, ANTES de habilitar
/// el turno del Jugador 1.
///
/// IMPORTANTE: este script es 100% independiente. No modifica
/// JengaGameManager, BlockLogic ni ningún otro script existente.
/// Solo usa la API pública que ya tiene JengaGameManager
/// (currentState y StartGame()) para pausar y reanudar el juego.
/// </summary>
public class GameStartCountdown : MonoBehaviour
{
    [Header("Configuración de tiempos")]
    [SerializeField] private float secondsPerNumber = 1f;
    [SerializeField] private float goDisplayTime = 0.8f;
    [SerializeField] private string goText = "¡YA!";

    [Header("Colores")]
    [SerializeField] private Color numberColor = new Color(1f, 0.85f, 0.15f);
    [SerializeField] private Color goColor = new Color(0.2f, 1f, 0.4f);

    private int currentNumber = 3;
    private bool showingGo = false;
    private bool isRunning = false;
    private float displayScale = 1f;
    private float numberAlpha = 0f;

    private IEnumerator Start()
    {
        // Espera (sin bloquear) a que el GameManager exista.
        // En la práctica esto se cumple en el primer frame, ya que
        // JengaGameManager asigna su Instance en Awake().
        while (JengaGameManager.Instance == null)
            yield return null;

        // Bloquea cualquier interacción del jugador durante la cuenta atrás.
        // CanPlayerInteract() en JengaGameManager exige currentState == PLAYER_TURN,
        // así que con esto BlockLogic simplemente ignora los toques/drags.
        JengaGameManager.Instance.currentState = JengaGameManager.GameState.WAITING_FOR_TRACKING;

        isRunning = true;
        yield return StartCoroutine(RunCountdownRoutine());
        isRunning = false;

        // Reanuda el flujo normal del juego, tal cual ya funcionaba antes.
        JengaGameManager.Instance.StartGame();

        // Esta instancia ya cumplió su propósito; se puede desactivar.
        enabled = false;
    }

    private IEnumerator RunCountdownRoutine()
    {
        for (int n = 3; n >= 1; n--)
        {
            currentNumber = n;
            showingGo = false;
            yield return StartCoroutine(PlayPopAnimation(secondsPerNumber));
        }

        showingGo = true;
        yield return StartCoroutine(PlayPopAnimation(goDisplayTime));
    }

    /// <summary>
    /// Animación "pop": el número aparece grande y se encoge de golpe,
    /// se mantiene, y luego se desvanece — el efecto clásico de carreras.
    /// </summary>
    private IEnumerator PlayPopAnimation(float totalDuration)
    {
        float popDuration = totalDuration * 0.35f;
        float holdDuration = totalDuration * 0.45f;
        float fadeDuration = totalDuration - popDuration - holdDuration;

        float t = 0f;
        while (t < popDuration)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / popDuration);
            displayScale = Mathf.Lerp(1.6f, 1f, EaseOutBack(p));
            numberAlpha = Mathf.Lerp(0f, 1f, p);
            yield return null;
        }

        displayScale = 1f;
        numberAlpha = 1f;
        yield return new WaitForSeconds(holdDuration);

        t = 0f;
        while (t < fadeDuration)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / fadeDuration);
            numberAlpha = Mathf.Lerp(1f, 0f, p);
            displayScale = Mathf.Lerp(1f, 1.15f, p);
            yield return null;
        }

        numberAlpha = 0f;
    }

    private float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }

    private void OnGUI()
    {
        if (!isRunning) return;

        float sw = Screen.width;
        float sh = Screen.height;

        // Fondo oscuro semitransparente para dar foco al número
        GUI.color = new Color(0f, 0f, 0f, 0.35f);
        GUI.DrawTexture(new Rect(0, 0, sw, sh), Texture2D.whiteTexture);
        GUI.color = Color.white;

        string label = showingGo ? goText : currentNumber.ToString();

        int baseFontSize = Mathf.RoundToInt(sh * (showingGo ? 0.14f : 0.22f));
        GUIStyle style = new GUIStyle(GUI.skin.label)
        {
            fontSize = baseFontSize,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };

        Color mainColor = showingGo ? goColor : numberColor;
        mainColor.a = numberAlpha;

        float boxW = sw * 0.6f;
        float boxH = sh * 0.3f;
        Rect rect = new Rect((sw - boxW) / 2f, (sh - boxH) / 2f, boxW, boxH);

        Matrix4x4 originalMatrix = GUI.matrix;
        Vector2 pivot = new Vector2(sw / 2f, sh / 2f);
        GUIUtility.ScaleAroundPivot(new Vector2(displayScale, displayScale), pivot);

        // Sombra para dar profundidad
        style.normal.textColor = new Color(0f, 0f, 0f, numberAlpha * 0.6f);
        Rect shadowRect = new Rect(rect.x + 6, rect.y + 6, rect.width, rect.height);
        GUI.Label(shadowRect, label, style);

        // Texto principal
        style.normal.textColor = mainColor;
        GUI.Label(rect, label, style);

        GUI.matrix = originalMatrix;
    }
}