using UnityEngine;

namespace Ashveil.View.Feel
{
    /// <summary>
    /// Tremblement de caméra par traumatisme : l'intensité décroît, le décalage suit un bruit de Perlin
    /// (pas d'aléatoire pur, qui donne un tremblement « sale »). Purement visuel.
    /// </summary>
    public sealed class CameraShake : MonoBehaviour
    {
        [SerializeField] float maxOffset = 0.35f;
        [SerializeField] float maxRoll = 2.5f;
        [SerializeField] float frequency = 28f;
        [SerializeField] float decayPerSecond = 2.2f;

        float _trauma;
        Vector3 _restLocalPos;
        Quaternion _restLocalRot;

        void Awake()
        {
            _restLocalPos = transform.localPosition;
            _restLocalRot = transform.localRotation;
        }

        /// <summary>Ajoute du traumatisme, entre 0 et 1. Les coups s'additionnent, plafonnés à 1.</summary>
        public void Add(float amount) => _trauma = Mathf.Min(1f, _trauma + amount);

        void LateUpdate()
        {
            if (_trauma <= 0f)
            {
                transform.localPosition = _restLocalPos;
                transform.localRotation = _restLocalRot;
                return;
            }

            float shake = _trauma * _trauma; // courbe quadratique : les petits coups restent discrets
            float t = Time.unscaledTime * frequency;
            var offset = new Vector3(
                (Mathf.PerlinNoise(t, 0.1f) * 2f - 1f) * maxOffset * shake,
                (Mathf.PerlinNoise(0.2f, t) * 2f - 1f) * maxOffset * shake,
                0f);
            float roll = (Mathf.PerlinNoise(t, t) * 2f - 1f) * maxRoll * shake;

            transform.localPosition = _restLocalPos + offset;
            transform.localRotation = _restLocalRot * Quaternion.Euler(0f, 0f, roll);

            _trauma = Mathf.Max(0f, _trauma - decayPerSecond * Time.unscaledDeltaTime);
        }
    }
}
