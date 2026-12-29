using UnityEngine;
using UnityEngine.UI;
public class BlockerPanelWhenPause : MonoBehaviour
{
    [SerializeField] private GameObject[] blockPanels;
    [SerializeField] private Button buttonPlay, buttonPause, buttonResume;
    bool isPlay;
    void Awake()
    {
        buttonPlay.onClick.AddListener(ButtonPlay);
        buttonPause.onClick.AddListener(ButtonPause);
        buttonResume.onClick.AddListener(ButtonPlay);
    }
    // Start is called before the first frame update
    void Start()
    {
        isPlay = false;
        PanelBlocker();
    }
    private void PanelBlocker()
    {
        foreach (GameObject panel in blockPanels)
        {
            if (panel != null)
            {
                panel.SetActive(!isPlay);
            }
        }
    }
    public void ButtonPlay()
    {
        isPlay = true;
        PanelBlocker();
    }
    public void ButtonPause()
    {
        isPlay = false;
        PanelBlocker();
    }
    void OnDestroy()
    {
        buttonPlay.onClick.RemoveListener(ButtonPlay);
        buttonPause.onClick.RemoveListener(ButtonPause);
        buttonResume.onClick.RemoveListener(ButtonPlay);
    }
}
