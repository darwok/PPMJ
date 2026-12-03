using UnityEngine;

/// <summary>
/// Aplica un destello de daño (Fresnel en Shader Graph o Emission/BaseColor de respaldo)
/// usando MaterialPropertyBlock para no duplicar materiales en memoria.
/// Funciona tanto en Vagones como en Enemigos.
/// </summary>
public class DamageHitFlash : MonoBehaviour
{
    [Header("Configuración del Destello de Daño")]
    [SerializeField] private Color flashColor = new Color(1f, 0.22f, 0.12f, 1f);
    [Range(0.05f, 0.5f)]
    [SerializeField] private float flashDuration = 0.16f;
    [Range(0.5f, 4f)]
    [SerializeField] private float maxIntensity = 2.0f;

    [Header("Nombres de Propiedades en Shader Graph (URP)")]
    [Tooltip("Reference del float de intensidad en tu Shader Graph Fresnel")]
    [SerializeField] private string fresnelIntensityProp = "_FresnelIntensity";
    [Tooltip("Reference del color del Fresnel en tu Shader Graph")]
    [SerializeField] private string fresnelColorProp = "_FresnelColor";

    private Renderer[] renderers;
    private MaterialPropertyBlock propBlock;
    private float flashTimer;
    private bool isFlashing;

    private int fresnelIntensityId;
    private int fresnelColorId;
    private int emissionColorId;

    private void Awake()
    {
        propBlock = new MaterialPropertyBlock();
        fresnelIntensityId = Shader.PropertyToID(fresnelIntensityProp);
        fresnelColorId = Shader.PropertyToID(fresnelColorProp);
        emissionColorId = Shader.PropertyToID("_EmissionColor");

        RefreshRenderers();
    }

    public void RefreshRenderers()
    {
        // Ignoramos los renderers de UI/Canvas o de torretas hijas
        var all = GetComponentsInChildren<Renderer>(true);
        var valid = new System.Collections.Generic.List<Renderer>();

        foreach (Renderer r in all)
        {
            if (r == null) continue;
            if (r is ParticleSystemRenderer) continue;
            if (r.GetComponentInParent<Turret>() != null) continue;
            if (r.GetComponentInParent<TurretFlow>() != null) continue;
            if (r.GetComponent<TurretSlotMarker>() != null) continue;
            valid.Add(r);
        }

        renderers = valid.ToArray();
    }

    public void TriggerFlash()
    {
        if (renderers == null || renderers.Length == 0)
            RefreshRenderers();

        flashTimer = flashDuration;
        isFlashing = true;
        ApplyFlashValue(1f);
    }

    private void Update()
    {
        if (!isFlashing) return;

        flashTimer -= Time.deltaTime;
        if (flashTimer <= 0f)
        {
            isFlashing = false;
            ApplyFlashValue(0f);
        }
        else
        {
            float normalized = Mathf.Clamp01(flashTimer / Mathf.Max(0.01f, flashDuration));
            ApplyFlashValue(normalized);
        }
    }

    private void ApplyFlashValue(float normalized)
    {
        if (renderers == null) return;

        float intensity = normalized * maxIntensity;
        Color emissive = flashColor * (normalized * maxIntensity * 0.65f);

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;

            r.GetPropertyBlock(propBlock);

            // 1. Si usa tu Shader Graph con Fresnel, controla el borde luminoso
            propBlock.SetFloat(fresnelIntensityId, intensity);
            propBlock.SetColor(fresnelColorId, flashColor);

            // 2. Respaldo automático para materiales URP/Lit estándar (emisión suave al recibir daño)
            propBlock.SetColor(emissionColorId, normalized > 0.001f ? emissive : Color.black);

            r.SetPropertyBlock(propBlock);
        }
    }
}
