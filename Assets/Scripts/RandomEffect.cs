using System.Collections;
using UnityEngine.UI;
using UnityEngine;
using UnityEngine.Serialization;
using NaughtyAttributes;
using Unity.Netcode;

public class RandomEffect : NetworkBehaviour
{
    [SerializeField] float spinMaxVal = 10f;
    [SerializeField] float spinLockVal = 1f;
    [FormerlySerializedAs("duracion")]
    [Min(0.01f)]
    [SerializeField] float duration = 3f;
    [SerializeField] private Image modImage;
    [SerializeField] Modifiers[] modifiers;
    private GameObject currentBallMod;
    [SerializeField] Scorer[] scorer;
    [SerializeField] Material[] Outlines;
    [SerializeField] Timer timer;

    [HorizontalLine]
    [Header("AUDIO")]
    private AudioSource audioSource;

    // Índice del modificador elegido por el servidor; todos lo leen
    private readonly NetworkVariable<int> syncedModifierIndex = new NetworkVariable<int>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    float currentSpinVal = 0f;
    int currentModifierIndex = 0;
    GameObject activeEffect;
    bool isSpinning = false;
    Coroutine rouletteRoutine;
    Coroutine aliveRoutine;

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            StartModRoulette();
        }
    }

    public override void OnNetworkDespawn()
    {
        StopAllLocalCoroutines();
        isSpinning = false;
    }

    private void Update()
    {
        if (!IsServer) return;

        if (timer != null && timer.GetTimerStop() && activeEffect != null)
        {
            DespawnActiveEffect();
        }
    }

    public void StartModRoulette()
    {
        if (!IsServer) return;
        if (isSpinning) return;

        if (modifiers == null || modifiers.Length == 0)
        {
            Debug.LogWarning("RandomEffect: no modifiers assigned.", this);
            return;
        }

        for (int i = 0; i < modifiers.Length; i++)
        {
            if (modifiers[i] == null)
            {
                Debug.LogWarning($"RandomEffect: modifiers[{i}] is empty.", this);
                return;
            }
        }

        // Limpiar efecto anterior en red
        DespawnActiveEffect();
        currentBallMod = null;

        // El servidor decide el resultado final para que todos aterricen en el mismo
        int targetIndex = Random.Range(0, modifiers.Length);
        syncedModifierIndex.Value = targetIndex;

        StartRouletteClientRpc(targetIndex);
    }

    [Rpc(SendTo.Everyone)]
    void StartRouletteClientRpc(int targetIndex)
    {
        if (rouletteRoutine != null) StopCoroutine(rouletteRoutine);
        rouletteRoutine = StartCoroutine(SlowDownRoulette(targetIndex));
    }

    void OnDisable()
    {
        StopAllLocalCoroutines();
        isSpinning = false;
    }

    void StopAllLocalCoroutines()
    {
        if (rouletteRoutine != null)
        {
            StopCoroutine(rouletteRoutine);
            rouletteRoutine = null;
        }
        if (aliveRoutine != null)
        {
            StopCoroutine(aliveRoutine);
            aliveRoutine = null;
        }
    }

    IEnumerator SlowDownRoulette(int targetIndex)
    {
        isSpinning = true;

        float elapsedTime = 0f;
        currentSpinVal = spinMaxVal;

        currentModifierIndex = Random.Range(0, modifiers.Length);
        float slotProgress = 0f;

        while (elapsedTime < duration)
        {
            elapsedTime += Time.deltaTime;

            float t = Mathf.Clamp01(elapsedTime / duration);
            currentSpinVal = spinLockVal + (spinMaxVal - spinLockVal) * Mathf.Pow(1f - t, 3f);

            slotProgress += currentSpinVal * Time.deltaTime;
            while (slotProgress >= 1f)
            {
                slotProgress -= 1f;
                currentModifierIndex = (currentModifierIndex + 1) % modifiers.Length;
            }

            if (modImage != null)
                modImage.sprite = modifiers[currentModifierIndex].GetSprite();

            yield return null;
        }

        // Forzar que todos terminen exactamente en el índice decidido por el servidor
        currentModifierIndex = targetIndex;
        if (modImage != null)
            modImage.sprite = modifiers[currentModifierIndex].GetSprite();

        currentSpinVal = spinLockVal;
        isSpinning = false;

        if (IsServer)
        {
            currentBallMod = modifiers[currentModifierIndex].GetPrefab();
            ApplyModifier();
        }

        rouletteRoutine = null;
    }

    void ApplyModifier()
    {
        if (!IsServer) return;

        DespawnActiveEffect();

        if (currentBallMod == null) return;

        activeEffect = Instantiate(currentBallMod, transform.position, Quaternion.identity);

        NetworkObject netObj = activeEffect.GetComponent<NetworkObject>();
        if (netObj != null)
        {
            netObj.Spawn();
        }
        else
        {
            Debug.LogWarning($"RandomEffect: el prefab '{currentBallMod.name}' necesita un componente NetworkObject para sincronizarse en red.", activeEffect);
        }

        ApplyVisualsAndScorers(activeEffect);

        if (aliveRoutine != null) StopCoroutine(aliveRoutine);
        aliveRoutine = StartCoroutine(CheckIfAlive(activeEffect));
    }

    void ApplyVisualsAndScorers(GameObject target)
    {
        if (target == null) return;

        var customGravity = target.GetComponent<CustomGravity>();
        if (customGravity != null && Outlines != null && Outlines.Length > 0)
        {
            int n = Mathf.Clamp(customGravity.positionScore, 0, Outlines.Length - 1);
            var renderer = target.GetComponentInChildren<MeshRenderer>();
            if (renderer != null)
                renderer.material = Outlines[n];
        }

        if (scorer != null)
        {
            for (int i = 0; i < scorer.Length; i++)
            {
                if (scorer[i] == null) continue;
                scorer[i].setBall(target);
                scorer[i].desactivateCol();
            }
        }
    }

    void DespawnActiveEffect()
    {
        if (activeEffect == null) return;

        if (IsServer)
        {
            NetworkObject netObj = activeEffect.GetComponent<NetworkObject>();
            if (netObj != null && netObj.IsSpawned)
                netObj.Despawn(true);
            else
                Destroy(activeEffect);
        }

        activeEffect = null;
    }

    static readonly WaitForSeconds aliveCheckDelay = new WaitForSeconds(0.25f);

    IEnumerator CheckIfAlive(GameObject target)
    {
        while (target != null)
        {
            yield return aliveCheckDelay;
        }

        aliveRoutine = null;
        OnEffectDestroyed();
    }

    void OnEffectDestroyed()
    {
        if (!IsServer) return;

        if (timer != null && !timer.GetTimerStop())
        {
            activeEffect = null;
            StartModRoulette();
        }
    }
}