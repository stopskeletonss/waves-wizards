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

public class NetworkStartButtons : MonoBehaviour
{
    [SerializeField] private int maxJoiningPlayers = 3;
    [SerializeField] private string lobbySceneName = "NetworkTest";
    private UnityTransport transport;
    private string joinCode = "";
    private string enteredJoinCode = "";
    private bool isConnecting = false;


    private void Awake()
    {
        transport = GetComponent<UnityTransport>();

        if (transport == null)
            return;

        DontDestroyOnLoad(gameObject);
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

        // indicator to enter the join code provided by the host
        GUI.Label(new Rect(10, 95, 180, 25), "Enter Join Code:");

        GUI.SetNextControlName("JoinCodeInput");
        enteredJoinCode = GUI.TextField(new Rect(10, 120, 180, 30), enteredJoinCode); // input field

        // connect to the host using the inputted join code
        if (GUI.Button(new Rect(10, 160, 180, 40), "Join Game"))
            JoinGameWithRelay();

        GUI.enabled = true;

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
        }
        finally
        {
            isConnecting = false;
        }
    }


    // called when the Join Game button is pressed
    public async void JoinGameWithRelay()
    {
        if (isConnecting || transport == null)
            return;

        string code = enteredJoinCode.Trim(); // get rid of any spaces after the code

        if (string.IsNullOrWhiteSpace(code))
            return;

        isConnecting = true;

        try
        {
            await InitializeServices();

            // join the host's existing Relay allocation
            JoinAllocation allocation = await RelayService.Instance.JoinAllocationAsync(code);

            // configure the client to connect through Relay
            transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, "dtls"));

            if (!NetworkManager.Singleton.StartClient())
                throw new Exception("Failed to start client.");

        }
        catch (Exception e)
        {
            Debug.LogException(e);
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
