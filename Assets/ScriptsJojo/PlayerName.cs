using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class PlayerName : MonoBehaviour
{
    public static string Name { get; private set; } = "Noname";

    [SerializeField] TMP_InputField nameInput;
    [SerializeField] TMP_Text NamePlayer;
    [SerializeField] GameObject buttonLogOut;
    [SerializeField] public bool OnStart;


    void Start()
    {
        nameInput.characterLimit = 8;
        print(PlayerPrefs.GetString("PlayerName"));
    }

    void Update()
    {
        if (Keyboard.current.enterKey.wasPressedThisFrame && OnStart)
        {
            if(string.IsNullOrEmpty(PlayerPrefs.GetString("PlayerName")))
            {
                CogerNombre();
            }
            
            if(!string.IsNullOrEmpty(PlayerPrefs.GetString("PlayerName")))
            {
                EnterGame();
            }
            
        }
    }

    void CogerNombre()
    {
        string n = nameInput.text.Trim();
        if (string.IsNullOrEmpty(n))
        {
            print("Nombre vacio");
            return;
        }

        Name = n;
        OnStart = false;
        SetName();
    }

    public void SetName()
    {
        PlayerPrefs.SetString("PlayerName", nameInput.text);
        PlayerPrefs.Save();
        print(PlayerPrefs.GetString("PlayerName"));
    }

    async void EnterGame()
    {
        await OnlineLeaderboard.SetNameAsync(Name);
        SceneManager.LoadScene(1);
    }

    public void PlayButton()
    {
        if (string.IsNullOrEmpty(PlayerPrefs.GetString("PlayerName")))
        {
            nameInput.gameObject.SetActive(true);
            buttonLogOut.SetActive(false);
        }
        else
        {
            NamePlayer.text = PlayerPrefs.GetString("PlayerName");
            nameInput.gameObject.SetActive(false);
            buttonLogOut.SetActive(true);
        }
        OnStart = true;
    }

    public void Logout()
    {
        nameInput.gameObject.SetActive(true);
        PlayerPrefs.DeleteAll();
    }

    public void BackButton()
    {
        OnStart = false;
    }
}