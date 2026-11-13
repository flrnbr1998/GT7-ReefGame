using TMPro;
using UnityEngine;
using VContainer;

[RequireComponent(typeof(SphereCollider))]
public class QuestNpcHandler : MonoBehaviour
{
    [SerializeField] private QuestDialog _dialog;
    [SerializeField] private float _interactRadius = 3f;
    [SerializeField] private KeyCode _interactKey = KeyCode.E;
    [SerializeField] private TMP_Text _label;
    [SerializeField] private float _rewardDisplaySeconds = 4f;

    [Inject] private IQuestService _quests;

    private int _questIndex;
    private bool _playerInRange;
    private string _rewardText;
    private float _rewardShownUntil;

    private bool AllQuestsCompleted =>
        _dialog == null || _dialog.quests == null || _questIndex >= _dialog.quests.Length;

    private string Greeting =>
        _dialog.greetingLines == null || _dialog.greetingLines.Length == 0
            ? string.Empty
            : _dialog.greetingLines[_questIndex % _dialog.greetingLines.Length];

    private void Awake()
    {
        var trigger = GetComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = _interactRadius;

        if (_label == null) _label = BuildLabel();
        _label.gameObject.SetActive(false);
    }

    private void Start()
    {
        _quests.OnQuestCompleted += HandleQuestCompleted;
    }

    private void OnDestroy()
    {
        if (_quests != null) _quests.OnQuestCompleted -= HandleQuestCompleted;
    }

    private void Update()
    {
        if (!_playerInRange) return;

        if (Input.GetKeyDown(_interactKey) && !AllQuestsCompleted && _quests.ActiveQuest == null)
        {
            _rewardShownUntil = 0f;
            _quests.StartQuest(_dialog.quests[_questIndex]);
        }

        _label.text = BuildLabelText();
        FaceCamera();
    }

    private string BuildLabelText()
    {
        if (Time.time < _rewardShownUntil) return _rewardText;
        if (AllQuestsCompleted) return "Danke!";

        QuestDefinition quest = _dialog.quests[_questIndex];
        if (_quests.ActiveQuest == quest)
            return $"{quest.displayText}\n{_quests.GetProgress()}/{quest.targetAmount}";
        if (_quests.ActiveQuest != null)
            return Greeting;
        return $"{Greeting}\n[{_interactKey}] Quest annehmen";
    }

    private void HandleQuestCompleted(QuestDefinition quest)
    {
        if (AllQuestsCompleted || quest != _dialog.quests[_questIndex]) return;

        _questIndex++;
        _rewardText = quest.rewardText;
        _rewardShownUntil = Time.time + _rewardDisplaySeconds;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsPlayer(other)) return;
        _playerInRange = true;
        _label.gameObject.SetActive(true);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!IsPlayer(other)) return;
        _playerInRange = false;
        _label.gameObject.SetActive(false);
    }

    private static bool IsPlayer(Collider other) =>
        other.CompareTag("Player") || other.transform.root.CompareTag("Player");

    private void FaceCamera()
    {
        Camera cam = PS_TiltFive.Core.CameraHelper.Main;
        if (cam == null) return;
        _label.transform.rotation =
            Quaternion.LookRotation(_label.transform.position - cam.transform.position);
    }

    private TMP_Text BuildLabel()
    {
        var labelObject = new GameObject("QuestLabel");
        labelObject.transform.SetParent(transform, false);
        labelObject.transform.localPosition = Vector3.up * 2f;

        var text = labelObject.AddComponent<TextMeshPro>();
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 3f;
        return text;
    }
}
