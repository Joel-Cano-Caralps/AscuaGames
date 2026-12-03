using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class UIManager : MonoBehaviour
{
    [SerializeField] GameObject MainMenu;
    [SerializeField] GameObject AnyKey;
    [SerializeField] Animator animatorTitle;
    [SerializeField] float time;
    private void Start()
    {
        MainMenu.SetActive(false);
    }

    private void Update()
    {
        if (Keyboard.current.anyKey.wasPressedThisFrame)
        {
            animatorTitle.SetTrigger("Title");
            AnyKey.SetActive(false);
            StartCoroutine(ActiveMainbMenu());
        }
            
    }

    public void Play()
    {
        SceneManager.LoadScene(1);
    }

    public void Exit()
    {
        print("Exit");
        Application.Quit();
    }

    IEnumerator ActiveMainbMenu()
    {
        yield return new WaitForSeconds(time);
        MainMenu.SetActive(true);        
    }
}
