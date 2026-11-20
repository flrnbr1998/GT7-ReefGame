using UnityEngine;
using VContainer;

public class PlayerController : MonoBehaviour, ISaveContributor
{
    [SerializeField] private float speed = 1f;
    [SerializeField] private Terrain terrain;
    [Tooltip("How fast the player turns towards the animal during a dialog (higher = faster).")]
    [SerializeField] private float _dialogTurnSharpness = 5f;

    [Inject] private IInputService _input;
    [Inject] private IDialogService _dialogs;

    private float _angle;

    private void Update()
    {
        Vector2 axis = _input.GetMovementAxis();
        float horizontal = axis.x;
        float vertical   = axis.y;

        _angle += horizontal * speed * Time.deltaTime;
        TurnTowardsDialogPartner();

        Vector3 direction = new Vector3(Mathf.Sin(_angle), 0f, Mathf.Cos(_angle));
        transform.rotation = Quaternion.LookRotation(direction);

        Vector3 newPos = transform.position + direction * vertical * speed * Time.deltaTime;
        newPos.y = SampleTerrainHeight(newPos);
        transform.position = newPos;
    }

    // _angle is the single source of the heading, so the dialog turn goes through it instead of setting the rotation.
    private void TurnTowardsDialogPartner()
    {
        if (_dialogs == null || !_dialogs.IsActive) return;
        Transform partner = _dialogs.Participant?.Anchor;
        if (partner == null) return;

        Vector3 toPartner = partner.position - transform.position;
        toPartner.y = 0f;
        if (toPartner.sqrMagnitude < 1e-4f) return;

        float target = Mathf.Atan2(toPartner.x, toPartner.z);
        float t = 1f - Mathf.Exp(-_dialogTurnSharpness * Time.unscaledDeltaTime);
        _angle = Mathf.LerpAngle(_angle * Mathf.Rad2Deg, target * Mathf.Rad2Deg, t) * Mathf.Deg2Rad;
    }

    public void Capture(SaveGameData data)
    {
        data.player.hasPose = true;
        data.player.position = transform.position;
        data.player.heading = _angle;
    }

    // A new slot keeps the scene's start position.
    public void Restore(SaveGameData data)
    {
        if (!data.player.hasPose) return;
        _angle = data.player.heading;
        Vector3 position = data.player.position;
        position.y = SampleTerrainHeight(position);
        transform.SetPositionAndRotation(position,
            Quaternion.LookRotation(new Vector3(Mathf.Sin(_angle), 0f, Mathf.Cos(_angle))));
    }

    private float SampleTerrainHeight(Vector3 position)
    {
        if (terrain == null) return position.y;
        Vector3 local = position - terrain.transform.position;
        return terrain.SampleHeight(local) + terrain.transform.position.y;
    }
}
