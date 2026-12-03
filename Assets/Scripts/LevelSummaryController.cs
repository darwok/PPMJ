using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LevelSummaryController : MonoBehaviour
{
    [System.Serializable]
    public class TurretRowUI
    {
        public string labelName;
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI damageOrPushText;
        public TextMeshProUGUI fireRateText;
        public TextMeshProUGUI rangeText;
    }

    [Header("Nombres de Escenas")]
    [SerializeField] private string startMenuScene = "StartMenu";
    [SerializeField] private string gameScene = "GameScene";

    [Header("Referencias del Canvas (Encabezado y Resumen)")]
    [SerializeField] private TextMeshProUGUI zoneHeaderText;
    [SerializeField] private TextMeshProUGUI lastPerkBannerText;
    [SerializeField] private TextMeshProUGUI wagonSummaryText;

    [Header("Filas de la Tabla de 5 Torretas (0=Área, 1=Rápida, 2=Pesada, 3=Lanzallamas, 4=Agua)")]
    [SerializeField] private TurretRowUI[] turretRows = new TurretRowUI[5];

    [Header("Botones de Acción")]
    [SerializeField] private Button saveAndExitButton;
    [SerializeField] private Button continueNextLevelButton;
    [SerializeField] private TextMeshProUGUI continueButtonText;

    [Header("Valores Base de Referencia para la Tabla")]
    [SerializeField] private float[] baseDamages = new float[] { 25f, 15f, 60f, 3f, 0f };
    [SerializeField] private float[] baseFireRates = new float[] { 1.2f, 0.4f, 1.8f, 0.08f, 0.25f };
    [SerializeField] private float[] baseRanges = new float[] { 14f, 18f, 20f, 12f, 15f };
    [SerializeField] private float baseWaterKnockback = 3.5f;
    [SerializeField] private float baseWagonHealth = 150f;

    private readonly string[] defaultTurretNames = new string[]
    {
        "Torreta 1 · Área / Esquirlas",
        "Torreta 2 · Cadencia Rápida",
        "Torreta 3 · Cañón Pesado",
        "Torreta 4 · Lanzallamas",
        "Torreta 5 · Agua (Empuje)"
    };

    private void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (saveAndExitButton != null)
        {
            saveAndExitButton.onClick.RemoveListener(SaveAndReturnToMainMenu);
            saveAndExitButton.onClick.AddListener(SaveAndReturnToMainMenu);
        }

        if (continueNextLevelButton != null)
        {
            continueNextLevelButton.onClick.RemoveListener(ContinueToNextLevel);
            continueNextLevelButton.onClick.AddListener(ContinueToNextLevel);
        }

        RefreshUI();
    }

    public void RefreshUI()
    {
        SavedRunState s = RunProgressionData.State;

        if (zoneHeaderText != null)
            zoneHeaderText.text = $"ZONA {s.currentZoneLevel} COMPLETADA";

        if (lastPerkBannerText != null)
            lastPerkBannerText.text = $"ÚLTIMO PERK OBTENIDO: {s.lastCollectedPerkDescription}";

        if (continueButtonText != null)
            continueButtonText.text = $"CONTINUAR A ZONA {s.currentZoneLevel + 1}";

        for (int i = 0; i < turretRows.Length && i < 5; i++)
        {
            TurretRowUI row = turretRows[i];
            if (row == null) continue;

            if (row.nameText != null)
                row.nameText.text = string.IsNullOrEmpty(row.labelName) ? defaultTurretNames[i] : row.labelName;

            if (row.damageOrPushText != null)
            {
                if (i == 4)
                {
                    float kbExtra = s.waterTurretKnockbackBonus;
                    float kbTotal = baseWaterKnockback + kbExtra;
                    row.damageOrPushText.text = $"{baseWaterKnockback:F1}m  <color=#4ADE80>(+{kbExtra:F1}m)</color>  =  <b>{kbTotal:F1}m</b>";
                }
                else
                {
                    float dBase = baseDamages[i];
                    float dFlat = s.turretFlatDamageBonus[i];
                    float dGlobalPct = s.globalTurretDamagePct * 100f;
                    float dTotal = (dBase + dFlat) * (1f + s.globalTurretDamagePct);
                    row.damageOrPushText.text = $"{dBase:F0}  <color=#4ADE80>(+{dFlat:F0} / +{dGlobalPct:F0}%)</color>  =  <b>{dTotal:F1}</b>";
                }
            }

            if (row.fireRateText != null)
            {
                float spdPct = (s.turretAtkSpeedBonusPct[i] + s.globalTurretAtkSpeedPct) * 100f;
                float baseShots = 1f / Mathf.Max(0.01f, baseFireRates[i]);
                float totalShots = baseShots * (1f + s.turretAtkSpeedBonusPct[i] + s.globalTurretAtkSpeedPct);
                row.fireRateText.text = $"{baseShots:F1}/s  <color=#38BDF8>(+{spdPct:F0}%)</color>  =  <b>{totalShots:F1}/s</b>";
            }

            if (row.rangeText != null)
            {
                float rBase = baseRanges[i];
                float rExtra = s.turretRangeBonusMeters[i] + s.globalTurretRangeMeters;
                float rTotal = rBase + rExtra;
                row.rangeText.text = $"{rBase:F0}m  <color=#FACC15>(+{rExtra:F0}m)</color>  =  <b>{rTotal:F0}m</b>";
            }
        }

        if (wagonSummaryText != null)
        {
            float wTotal = baseWagonHealth + s.wagonExtraMaxHealth;
            wagonSummaryText.text =
                $"<b>VAGONES NUEVOS:</b> Vida Máx {baseWagonHealth:F0} <color=#4ADE80>(+{s.wagonExtraMaxHealth:F0})</color> = <b>{wTotal:F0} HP</b>   |   " +
                $"<b>BONOS GLOBALES:</b> +{s.globalTurretAtkSpeedPct * 100f:F0}% Vel. Ataque  ·  +{s.globalTurretRangeMeters:F0}m Rango  ·  +{s.globalTurretDamagePct * 100f:F0}% Daño";
        }
    }

    public void SaveAndReturnToMainMenu()
    {
        if (SoundList.Instance != null) SoundList.Instance.PlaySound("UI_Click");
        RunProgressionData.State.currentZoneLevel++;
        RunProgressionData.SaveCurrentRunForContinue();
        SceneManager.LoadScene(startMenuScene);
    }

    public void ContinueToNextLevel()
    {
        if (SoundList.Instance != null) SoundList.Instance.PlaySound("UI_Click");
        RunProgressionData.State.currentZoneLevel++;
        Level2.AdvanceLevel();
        RunProgressionData.SaveCurrentRunForContinue();
        SceneManager.LoadScene(gameScene);
    }
}
