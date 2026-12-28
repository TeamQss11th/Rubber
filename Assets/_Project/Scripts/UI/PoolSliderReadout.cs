using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Rubber.UI
{
    [RequireComponent(typeof(TMP_Text))]
    public sealed class PoolSliderReadout : MonoBehaviour
    {
        [SerializeField] Slider slider;
        TMP_Text label;

        void Awake() => label = GetComponent<TMP_Text>();

        public void Bind(Slider source)
        {
            if (isActiveAndEnabled) slider.onValueChanged.RemoveListener(Refresh);
            slider = source;
            if (isActiveAndEnabled) OnEnable();
        }

        void OnEnable()
        {
            Refresh(slider.value);
            slider.onValueChanged.AddListener(Refresh);
        }

        void OnDisable() => slider.onValueChanged.RemoveListener(Refresh);

        void Refresh(float value) => label.SetText("{0}", Mathf.Round(value * 100f));
    }
}
