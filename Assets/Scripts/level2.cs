using UnityEngine;

public class Level2 : MonoBehaviour
{
    // Persiste entre recargas de escena (no se guarda en disco)
    public static int LevelIndex { get; private set; }

    [Header("Suelo")]
    [SerializeField] private Renderer floorRenderer;
    [SerializeField] private Texture[] levelFloorTextures;

    [Header("Dificultad")]
    [Min(0f)]
    [SerializeField] private float spawnRateIncreasePerLevel = 0.25f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlayModeStart()
    {
        LevelIndex = 0;
    }

    public static void AdvanceLevel()
    {
        LevelIndex++;
    }

    public static void ResetProgress()
    {
        LevelIndex = 0;
    }

    void Start()
    {
        if (LevelIndex > 0 && floorRenderer != null
            && levelFloorTextures != null && levelFloorTextures.Length > 0)
        {
            Texture texture = levelFloorTextures[(LevelIndex - 1) % levelFloorTextures.Length];
            if (texture != null)
                floorRenderer.material.mainTexture = texture;
        }

        if (EnemySpawnerAndTreadmill.Instance != null)
        {
            EnemySpawnerAndTreadmill.Instance.SetLevelSpawnMultiplier(
                1f + LevelIndex * spawnRateIncreasePerLevel);
        }
    }
}
