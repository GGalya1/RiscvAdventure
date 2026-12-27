using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

public class RegisterFieldPanelUI : MonoBehaviour, IWriteEnablePanel
{
    [FormerlySerializedAs("_weButton")] [SerializeField]
    private Button weButton;

    public TextMeshProUGUI titleText;

    public TextMeshProUGUI[] registerText;
    public Button WeButton => weButton;

    private void Awake()
    {
        titleText.text = "Register Field";
    }

    public void Display(IReadOnlyList<int> values)
    {
        for (var i = 0; i < registerText.Length && i < values.Count; i++)
        {
            // Not SetText("{0}", ...): it takes floats, and those can't hold every 32-bit register value exactly.
            registerText[i].text = i == 15
                ? $"r15 (pc):\n{values[i]}"
                : $"r{i}: {values[i]}";
        }
    }
}