using UnityEngine.SceneManagement;
using System;
using System.Threading.Tasks;
using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Core;
using Unity.Services.Authentication;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using Unity.Networking.Transport.Relay;
using TMPro;

public class NetworkStartButtons : MonoBehaviour
{
    [SerializeField] private int maxJoiningPlayers = 3;
    [SerializeField] private string lobbySceneName = "Hub";
    [SerializeField] private SceneLoader sceneLoader;
    private UnityTransport transport;
    private string joinCode = "";
    private string enteredJoinCode = "";
    private bool isConnecting = false;
    private bool sceneEventsSubscribed;

    [Header("UI")]
    [SerializeField] private TMP_InputField roomCodeInput;


    private void Awake()
    {
        transport = GetComponent<UnityTransport>();

        if (transport == null)
            return;

        DontDestroyOnLoad(gameObject);
    }


    private void SubscribeToSceneEvents()
    {
        if (NetworkManager.Singleton == null)
            return;

        if (NetworkManager.Singleton.SceneManager == null)
            return;

        if (sceneEventsSubscribed)
            return;

        NetworkManager.Singleton.SceneManager.OnSceneEvent += OnSceneEvent; // listen for scene loading and completion events
        NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnect; // listen for clients disconnecting

        sceneEventsSubscribed = true;
    }


    private void OnDestroy()
{
    if (NetworkManager.Singleton == null)
        return;

    // unsubscribe from events to prevent callbacks on destroyed objects
    if (sceneEventsSubscribed &&
        NetworkManager.Singleton.SceneManager != null)
    {
        NetworkManager.Singleton.SceneManager.OnSceneEvent -= OnSceneEvent;
        NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnect;
    }
}


    private void OnSceneEvent(SceneEvent sceneEvent)
    {
        Debug.Log("Scene event received: " + sceneEvent.SceneEventType);

        if (sceneEvent.SceneEventType == SceneEventType.LoadComplete &&
            sceneEvent.ClientId == NetworkManager.Singleton.LocalClientId)
        {
            Debug.Log("Local scene loading complete!");
            sceneLoader.HideLoadingScreen();
        }
    }


    private void OnClientDisconnect(ulong clientId)
    {
        // check whether the disconnected client is this local player
        if (NetworkManager.Singleton != null &&
            clientId == NetworkManager.Singleton.LocalClientId)
        {
            // hide the loading screen if the connection fails
            sceneLoader.HideLoadingScreen();
        }
    }


    private void Update()
    {
        // copy the join code when C is pressed, as long as a code exists
        if (Input.GetKeyDown(KeyCode.C) &&
            !string.IsNullOrEmpty(joinCode) &&
            GUI.GetNameOfFocusedControl() != "JoinCodeInput")
        {
            GUIUtility.systemCopyBuffer = joinCode;
        }
    }

    private void OnGUI()
    {
        GUI.enabled = !isConnecting && NetworkManager.Singleton != null && !NetworkManager.Singleton.IsListening;

        // show the code that other players need to be able to join
        if (!string.IsNullOrEmpty(joinCode))
        {
            GUI.Label(new Rect(10, 215, 400, 25),
                "Share this code: " + joinCode);

            GUI.Label(new Rect(10, 245, 400, 25),
                "Press C to copy the join code");
        }
    }


    // called when the Start Host button is pressed
    public async void StartHostWithRelay()
    {
        if (isConnecting)
            return;

        if (transport == null)
            return;

        if (NetworkManager.Singleton == null)
            return;

        isConnecting = true;
        sceneLoader.ShowLoadingScreen(); // display loading screen

        try
        {
            await InitializeServices();

            // allocate slots for remote players
            Allocation allocation = await RelayService.Instance.CreateAllocationAsync(maxJoiningPlayers);

            // configure Unity Transport to use Relay
            transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, "dtls"));

            // generate the code that clients will enter
            joinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);

            if (!NetworkManager.Singleton.StartHost())
                throw new Exception("Failed to start host.");

            SubscribeToSceneEvents();

            Debug.Log("Host successfully started!");

            var sceneStatus = NetworkManager.Singleton.SceneManager.LoadScene(
                lobbySceneName,
                LoadSceneMode.Single
            );

            Debug.Log("Scene loading status: " + sceneStatus);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            sceneLoader.HideLoadingScreen();
        }
        finally
        {
            isConnecting = false;
        }
    }


    // called when the player tries to join an existing lobby
    public async void JoinGameWithRelay()
    {
        if (isConnecting || transport == null)
            return;

        enteredJoinCode = roomCodeInput.text.Trim();

        if (string.IsNullOrWhiteSpace(enteredJoinCode))
            return;

        isConnecting = true;
        sceneLoader.ShowLoadingScreen(); // display loading screen

        try
        {
            await InitializeServices();

            // join the host's existing Relay allocation
            JoinAllocation allocation = await RelayService.Instance.JoinAllocationAsync(enteredJoinCode);

            // configure the client to connect through Relay
            transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, "dtls"));

            if (!NetworkManager.Singleton.StartClient())
                throw new Exception("Failed to start client.");

            SubscribeToSceneEvents();

        }
        catch (Exception e)
        {
            Debug.LogException(e);
            sceneLoader.HideLoadingScreen();
        }
        finally
        {
            isConnecting = false;
        }
    }


    public async Task InitializeServices()
    {
        // initialize Unity Services once per application session
        if (UnityServices.State != ServicesInitializationState.Initialized)
            await UnityServices.InitializeAsync();

        // sign in without requiring the player to create an account
        if (!AuthenticationService.Instance.IsSignedIn)
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
    }
}
