using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public class NetworkMainMenu : MonoBehaviour
{
    [SerializeField] GameObject MainMenu;

    private void OnEnable()
    {
        
    }

    public void CreateGame()
    {
        NetworkManager.Singleton.StartHost();
        NetworkManager.Singleton.SceneManager.LoadScene("SampleScene", LoadSceneMode.Single);
    }

    public void JoinGame()
    {
        NetworkManager.Singleton.StartClient();
    }
}
