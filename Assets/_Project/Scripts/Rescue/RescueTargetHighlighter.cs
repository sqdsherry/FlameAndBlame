using UnityEngine;

namespace FlameAndBlame.Rescue
{
    public class RescueTargetHighlighter : MonoBehaviour
    {
        [SerializeField] private Renderer[] mainRenderers;
        [SerializeField] private GameObject[] outlineShells;

        private MaterialPropertyBlock _mainPropBlock;
        private MaterialPropertyBlock _outlinePropBlock;
        private Vector3[] _outlineBaseScales;
        private Renderer[] _outlineRenderers;
        private float _lastWeight = -1f;
        private bool _initialized;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private void Awake()
        {
            EnsureInitialized();
        }

        private void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }
            _initialized = true;

            _mainPropBlock = new MaterialPropertyBlock();
            _outlinePropBlock = new MaterialPropertyBlock();

            int shellCount = outlineShells != null ? outlineShells.Length : 0;
            _outlineBaseScales = new Vector3[shellCount];
            _outlineRenderers = new Renderer[shellCount];

            for (int i = 0; i < shellCount; i++)
            {
                GameObject shell = outlineShells[i];
                if (shell == null)
                {
                    continue;
                }

                _outlineBaseScales[i] = shell.transform.localScale;
                _outlineRenderers[i] = shell.GetComponent<Renderer>();
                shell.SetActive(false);
            }
        }

        public void SetHighlight(float weight01, Color color, float emissionIntensity)
        {
            EnsureInitialized();
            float w = Mathf.Clamp01(weight01);
            bool showOutline = w > 0.08f;

            if (outlineShells != null)
            {
                float pulse = showOutline ? 1f + Mathf.Sin(Time.time * 5.5f) * (0.03f * w) : 1f;
                Color shellColor = Color.Lerp(color * 0.6f, color * 1.15f, w);
                shellColor.a = 1f;

                for (int i = 0; i < outlineShells.Length; i++)
                {
                    GameObject shell = outlineShells[i];
                    if (shell == null)
                    {
                        continue;
                    }

                    if (shell.activeSelf != showOutline)
                    {
                        shell.SetActive(showOutline);
                    }

                    if (showOutline)
                    {
                        shell.transform.localScale = _outlineBaseScales[i] * pulse;
                        Renderer shellRend = _outlineRenderers != null && i < _outlineRenderers.Length ? _outlineRenderers[i] : null;
                        if (shellRend != null)
                        {
                            shellRend.GetPropertyBlock(_outlinePropBlock);
                            _outlinePropBlock.SetColor(BaseColorId, shellColor);
                            shellRend.SetPropertyBlock(_outlinePropBlock);
                        }
                    }
                }
            }

            if (mainRenderers != null && (Mathf.Abs(w - _lastWeight) > 0.002f || w > 0f))
            {
                Color emission = color * (w * emissionIntensity);
                for (int i = 0; i < mainRenderers.Length; i++)
                {
                    Renderer rend = mainRenderers[i];
                    if (rend == null)
                    {
                        continue;
                    }

                    rend.GetPropertyBlock(_mainPropBlock);
                    _mainPropBlock.SetColor(EmissionColorId, emission);
                    rend.SetPropertyBlock(_mainPropBlock);
                }
            }

            _lastWeight = w;
        }

        public Bounds ComputeWorldBounds()
        {
            if (mainRenderers == null || mainRenderers.Length == 0)
            {
                return new Bounds(transform.position, Vector3.one * 0.8f);
            }

            bool hasAny = false;
            Bounds bounds = default;

            for (int i = 0; i < mainRenderers.Length; i++)
            {
                Renderer rend = mainRenderers[i];
                if (rend == null || !rend.enabled)
                {
                    continue;
                }

                if (!hasAny)
                {
                    bounds = rend.bounds;
                    hasAny = true;
                }
                else
                {
                    bounds.Encapsulate(rend.bounds);
                }
            }

            return hasAny ? bounds : new Bounds(transform.position, Vector3.one * 0.8f);
        }

        public void SetReferences(Renderer[] mains, GameObject[] shells)
        {
            mainRenderers = mains;
            outlineShells = shells;
        }
    }
}
