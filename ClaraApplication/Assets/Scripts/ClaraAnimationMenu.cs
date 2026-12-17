using UnityEngine;
using UnityEngine.UI;

public class ClaraAnimationMenu : MonoBehaviour
{
    private const int VisibleRows = 5;
    private const float PoseHoldSeconds = 2f;
    private static readonly int PreviewState =
        Animator.StringToHash("Base Layer.Animation Preview");
    private static readonly int PreviewSpeed = Animator.StringToHash("previewSpeed");

    [SerializeField] private Animator animator;
    [SerializeField] private AnimationClip previewSlot;
    [SerializeField] private AnimationClip[] animations;
    [SerializeField] private Button toggleButton;
    [SerializeField] private ScrollRect picker;
    [SerializeField] private Button animationButtonPrefab;

    private RuntimeAnimatorController originalController;
    private AnimatorOverrideController previewController;

    private void Awake()
    {
        picker.gameObject.SetActive(false);
        originalController = animator.runtimeAnimatorController;
        previewController = new AnimatorOverrideController(originalController);
        animator.runtimeAnimatorController = previewController;

        int count = 0;
        foreach (AnimationClip clip in animations)
        {
            if (clip == null)
                continue;

            Button row = Instantiate(animationButtonPrefab, picker.content);
            row.name = clip.name;
            row.onClick.AddListener(() => Play(clip));
            count++;
        }

        var layout = picker.content.GetComponent<VerticalLayoutGroup>();
        float rowHeight = ((RectTransform)animationButtonPrefab.transform).rect.height;
        int rows = Mathf.Min(count, VisibleRows);
        float height = layout.padding.vertical + rows * rowHeight +
            Mathf.Max(0, rows - 1) * layout.spacing;

        ((RectTransform)picker.transform).SetSizeWithCurrentAnchors(
            RectTransform.Axis.Vertical, height);
        picker.vertical = count > VisibleRows;
        toggleButton.interactable = count > 0;
        toggleButton.onClick.AddListener(Toggle);
    }

    private void Toggle()
    {
        bool opening = !picker.gameObject.activeSelf;
        picker.gameObject.SetActive(opening);
        if (!opening)
            return;

        LayoutRebuilder.ForceRebuildLayoutImmediate(picker.content);
        picker.StopMovement();
        picker.verticalNormalizedPosition = 1f;
    }

    private void Play(AnimationClip clip)
    {
        previewController[previewSlot] = clip;
        // Mixamo pose takes can contain only one frame.
        bool isSingleFramePose = clip.length > 0f && clip.length * clip.frameRate <= 1.5f;
        float speed = isSingleFramePose ? clip.length / PoseHoldSeconds : 1f;
        animator.SetFloat(PreviewSpeed, speed);
        animator.Play(PreviewState, 0, 0f);
    }

    private void OnDestroy()
    {
        if (toggleButton != null)
            toggleButton.onClick.RemoveListener(Toggle);

        if (previewController == null)
            return;

        if (animator != null && animator.runtimeAnimatorController == previewController)
            animator.runtimeAnimatorController = originalController;

        Destroy(previewController);
    }
}
