using UnityEngine;

namespace LumiWorld.Events.WorldBoss
{
    /// <summary>
    /// Renders the live animated 3D Umbral Leviathan FBX into a transparent RenderTexture
    /// for the World Boss Event Center stage, cycling smoothly through SwimIdle, Dive, and Breach.
    /// </summary>
    public sealed class WorldBoss3DStage : MonoBehaviour
    {
        private GameObject stageRoot;
        private GameObject bossInstance;
        private Animation bossAnim;
        private Camera stageCamera;
        private RenderTexture targetTexture;

        private float animCycleTimer;
        private int animPhase; // 0=SwimIdle, 1=Dive, 2=Breach
        private float reactionLockTimer;
        private float baseYaw = 148f; // 3/4 heroic front-facing toward player camera

        public RenderTexture OutputTexture => targetTexture;

        public RenderTexture EnsureInitialized()
        {
            if (targetTexture != null && stageRoot != null)
            {
                stageRoot.SetActive(true);
                return targetTexture;
            }

            targetTexture = new RenderTexture(768, 360, 24, RenderTextureFormat.ARGB32);
            targetTexture.antiAliasing = 2;
            targetTexture.Create();

            stageRoot = new GameObject("WorldBoss3DStageRig");
            stageRoot.transform.position = new Vector3(0f, -460f, 0f);
            DontDestroyOnLoad(stageRoot);

            // Stage Camera (transparent clear so cosmic aurora backdrop shines behind!)
            var camObj = new GameObject("BossStageCamera");
            camObj.transform.SetParent(stageRoot.transform, false);
            camObj.transform.localPosition = new Vector3(0f, 0.35f, -4.35f);
            camObj.transform.localRotation = Quaternion.Euler(5f, 0f, 0f);
            stageCamera = camObj.AddComponent<Camera>();
            stageCamera.clearFlags = CameraClearFlags.SolidColor;
            stageCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            stageCamera.fieldOfView = 34f;
            stageCamera.nearClipPlane = 0.2f;
            stageCamera.farClipPlane = 30f;
            stageCamera.targetTexture = targetTexture;

            // Key Light (cool starlight)
            var keyObj = new GameObject("KeyLight");
            keyObj.transform.SetParent(stageRoot.transform, false);
            keyObj.transform.localPosition = new Vector3(-2.5f, 3.2f, -3.5f);
            keyObj.transform.localRotation = Quaternion.Euler(35f, 35f, 0f);
            var keyLight = keyObj.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = new Color(0.92f, 0.96f, 1f, 1f);
            keyLight.intensity = 1.35f;

            // Rim Light (golden-aqua aurora highlight)
            var rimObj = new GameObject("RimLight");
            rimObj.transform.SetParent(stageRoot.transform, false);
            rimObj.transform.localPosition = new Vector3(2.8f, 1.5f, 2.5f);
            var rimLight = rimObj.AddComponent<Light>();
            rimLight.type = LightType.Point;
            rimLight.color = new Color(0.45f, 0.88f, 1f, 1f);
            rimLight.range = 12f;
            rimLight.intensity = 3.2f;

            // Spawn animated Umbral Leviathan FBX
            var prefab = Resources.Load<GameObject>("Bosses/UmbralLeviathan_Animated");
            if (prefab != null)
            {
                bossInstance = Instantiate(prefab, stageRoot.transform);
                bossInstance.name = "UmbralLeviathan_3D";
                bossInstance.transform.localPosition = new Vector3(0f, -0.05f, 0f);
                bossInstance.transform.localRotation = Quaternion.Euler(6f, baseYaw, 0f);
                bossInstance.transform.localScale = Vector3.one * 0.98f;
                ApplyUrpBossMaterials(bossInstance);

                bossAnim = bossInstance.GetComponent<Animation>();
                if (bossAnim == null) bossAnim = bossInstance.GetComponentInChildren<Animation>();
                if (bossAnim != null)
                {
                    bossAnim.wrapMode = WrapMode.Loop;
                    PlayClipIfPresent("SwimIdle");
                }
            }

            return targetTexture;
        }

        private void ApplyUrpBossMaterials(GameObject root)
        {
            var diffuse = Resources.Load<Texture2D>("Bosses/UmbralLeviathan_Diffuse");
            var urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) urpLit = Shader.Find("Standard");
            if (urpLit == null) return;

            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var mat = new Material(urpLit);
                if (diffuse != null)
                {
                    mat.SetTexture("_BaseMap", diffuse);
                    mat.SetTexture("_MainTex", diffuse);
                }
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_Smoothness", 0.42f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.10f, 0.14f, 0.24f, 1f));
                renderers[i].sharedMaterial = mat;
            }
        }

        public void PlayBreachReaction()
        {
            reactionLockTimer = 2.8f;
            PlayClipIfPresent("Breach");
        }

        public void SetVisible(bool visible)
        {
            if (stageRoot != null)
                stageRoot.SetActive(visible);
        }

        private void Update()
        {
            if (stageRoot == null || !stageRoot.activeSelf || bossInstance == null)
                return;

            float dt = Time.unscaledDeltaTime;
            float t = Time.unscaledTime;

            // Gentle majestic swimming float & subtle turn so the Leviathan feels alive in 3D space
            float bobY = Mathf.Sin(t * 1.45f) * 0.10f;
            float yawSway = Mathf.Sin(t * 0.55f) * 16f;
            bossInstance.transform.localPosition = new Vector3(0f, -0.05f + bobY, 0f);
            bossInstance.transform.localRotation = Quaternion.Euler(6f + Mathf.Cos(t * 1.1f) * 4f, baseYaw + yawSway, 0f);

            if (bossAnim == null) return;

            if (reactionLockTimer > 0f)
            {
                reactionLockTimer -= dt;
                if (reactionLockTimer <= 0f)
                    PlayClipIfPresent("SwimIdle");
                return;
            }

            // Cycle smoothly: SwimIdle (5.5s) -> Dive (2.8s) -> Breach (2.8s)
            animCycleTimer += dt;
            if (animPhase == 0 && animCycleTimer >= 5.5f)
            {
                animPhase = 1;
                animCycleTimer = 0f;
                PlayClipIfPresent("Dive");
            }
            else if (animPhase == 1 && animCycleTimer >= 2.8f)
            {
                animPhase = 2;
                animCycleTimer = 0f;
                PlayClipIfPresent("Breach");
            }
            else if (animPhase == 2 && animCycleTimer >= 2.8f)
            {
                animPhase = 0;
                animCycleTimer = 0f;
                PlayClipIfPresent("SwimIdle");
            }
        }

        private void PlayClipIfPresent(string clipName)
        {
            if (bossAnim == null) return;
            foreach (AnimationState st in bossAnim)
            {
                if (st.name.IndexOf(clipName, System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    st.wrapMode = WrapMode.Loop;
                    bossAnim.CrossFade(st.name, 0.35f);
                    return;
                }
            }
            // Fallback to first clip
            foreach (AnimationState st in bossAnim)
            {
                st.wrapMode = WrapMode.Loop;
                bossAnim.CrossFade(st.name, 0.25f);
                return;
            }
        }

        private void OnDestroy()
        {
            if (targetTexture != null)
            {
                targetTexture.Release();
                Destroy(targetTexture);
                targetTexture = null;
            }
            if (stageRoot != null)
            {
                Destroy(stageRoot);
                stageRoot = null;
            }
        }
    }
}
