using Rubber.Gameplay.Player;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Rubber.UI
{
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class RestPrompt : MonoBehaviour
    {
        [SerializeField] PlayerRest player;
        [SerializeField] TMP_Text keyLabel, actionLabel;
        [SerializeField] string sit = "앉기", lieDown = "눕기", stand = "일어나기";
        [SerializeField, Min(0)] float standHintSeconds = 3f;

        CanvasGroup group;
        InputAction action;
        float hideAt, nextProbe;
        bool wasResting;
        PlayerRest.Pose available;

        void Awake()
        {
            group = GetComponent<CanvasGroup>();
            group.alpha = 0;
        }

        void Start()
        {
            if (!player || !keyLabel || !actionLabel) { enabled = false; return; }
            action = player.GetComponent<PlayerInputReader>().RestAction;
            if (action == null) { enabled = false; return; }
            keyLabel.text = action.GetBindingDisplayString();
        }

        void OnDisable()
        {
            if (group) group.alpha = 0;
            available = PlayerRest.Pose.Standing;
            nextProbe = 0;
        }

        void LateUpdate()
        {
            if (!player || !action.enabled || Time.timeScale == 0)
            {
                group.alpha = 0;
                return;
            }

            string hint = null;
            if (player.IsResting)
            {
                if (!wasResting) hideAt = Time.time + standHintSeconds;
                if (!player.IsStandingUp && Time.time < hideAt) hint = PoolMenuLanguage.Korean ? stand : "Stand up";
            }
            else
            {
                if (wasResting || Time.time >= nextProbe)
                {
                    available = player.AvailablePose;
                    nextProbe = Time.time + .05f;
                }
                if (available == PlayerRest.Pose.Seat) hint = PoolMenuLanguage.Korean ? sit : "Sit";
                if (available == PlayerRest.Pose.Reclined) hint = PoolMenuLanguage.Korean ? lieDown : "Lie down";
            }
            wasResting = player.IsResting;
            if (hint != null && actionLabel.text != hint) actionLabel.text = hint;
            group.alpha = Mathf.MoveTowards(group.alpha, hint == null ? 0 : 1, Time.deltaTime * 9);
        }
    }
}
