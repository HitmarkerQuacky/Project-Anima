using UniVRM10;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Vrm10Instance))]
public class ClaraViewerGaze : MonoBehaviour
{
    [SerializeField] private Transform viewerCamera;
    [SerializeField] private Transform fixedTarget;
    [SerializeField] private Image stateIcon;
    [SerializeField] private Sprite trackingIcon;
    [SerializeField] private Sprite fixedGazeIcon;
    [SerializeField] private bool trackViewer = true;

    private Vrm10Instance avatar;

    private void Awake()
    {
        avatar = GetComponent<Vrm10Instance>();
        avatar.LookAtTargetType = VRM10ObjectLookAt.LookAtTargetTypes.SpecifiedTransform;
        ApplyGaze();
    }

    public void ToggleTracking()
    {
        trackViewer = !trackViewer;
        ApplyGaze();
    }

    private void ApplyGaze()
    {
        // UniVRM resolves this target in LateUpdate after the Animator poses the head.
        avatar.LookAtTarget = trackViewer ? viewerCamera : fixedTarget;
        stateIcon.sprite = trackViewer ? trackingIcon : fixedGazeIcon;
    }
}
