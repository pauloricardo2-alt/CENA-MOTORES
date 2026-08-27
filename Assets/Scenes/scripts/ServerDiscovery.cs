using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using TMPro;
using UnityEngine;

public class ServerDiscovery : MonoBehaviour
{
    [Header("Configurações de Descoberta")]
    [Tooltip("Porta UDP onde o Unity vai escutar o broadcast do servidor Python.")]
    public int listenPort = 5006;

    [Header("UI Logs")]
    [SerializeField] private TextMeshProUGUI logTextUI;

    [Tooltip("Referência ao assistente principal para atualizarmos a URL do backend.")]
    public MetaQuestOpenAIAssistant assistant;

    private UdpClient udpClient;
    private Thread listenThread;
    private bool isListening = false;
    
    // Variável para armazenar a URL descoberta pela Thread e aplicá-layer na Thread Principal
    private string discoveredUrl = null;

    void Start()
    {
        if (assistant == null)
        {
            assistant = FindObjectOfType<MetaQuestOpenAIAssistant>();
        }

        StartListening();
    }

    private void StartListening()
    {
        try
        {
            udpClient = new UdpClient();
            udpClient.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            udpClient.Client.Bind(new IPEndPoint(IPAddress.Any, listenPort));
            
            isListening = true;
            listenThread = new Thread(ListenForBroadcast);
            listenThread.IsBackground = true;
            listenThread.Start();
            
            Debug.Log($"[ServerDiscovery] Escutando broadcasts UDP na porta {listenPort}...");
        }
        catch (Exception e)
        {
            Debug.LogError($"[ServerDiscovery] Falha ao iniciar escuta UDP: {e.Message}");
        }
    }

    private void ListenForBroadcast()
    {
        IPEndPoint groupEP = new IPEndPoint(IPAddress.Any, listenPort);
        
        try
        {
            while (isListening)
            {
                // Este método Receive bloqueia a Thread até que um pacote chegue
                byte[] bytes = udpClient.Receive(ref groupEP);
                string message = Encoding.UTF8.GetString(bytes);

                // Verificamos se a mensagem começa com a nossa "senha" combinada
                if (message.StartsWith("INOVAEDUCA_SERVER:"))
                {
                    // A mensagem é "INOVAEDUCA_SERVER:5005"
                    string[] parts = message.Split(':');
                    string serverPort = parts.Length > 1 ? parts[1] : "5005";
                    
                    // groupEP.Address contém o IP do PC que rodou o Python
                    string serverIP = groupEP.Address.ToString();
                    
                    // Montamos a URL final
                    discoveredUrl = $"http://{serverIP}:{serverPort}";
                    
                    Debug.Log($"[ServerDiscovery] Pacote recebido de {serverIP}! URL configurada para {discoveredUrl}");
                    logTextUI.text += $"backend configurado para {discoveredUrl}";
                    // Como já descobrimos, podemos parar de escutar
                    isListening = false;
                }
            }
        }
        catch (SocketException)
        {
            // SocketException é normal quando chamamos udpClient.Close() de fora
        }
        catch (Exception e)
        {
            Debug.LogError($"[ServerDiscovery] Erro na Thread UDP: {e.Message}");
        }
    }

    void Update()
    {
        // O Unity exige que alterações nos componentes ocorram na Thread principal.
        // Por isso checamos a variável discoveredUrl no Update.
        if (discoveredUrl != null)
        {
            if (assistant != null)
            {
                assistant.SetBackendUrl(discoveredUrl);
            }
            
            // Limpamos para não chamar de novo
            discoveredUrl = null;
        }
    }

    private void OnDestroy()
    {
        isListening = false;
        
        if (udpClient != null)
        {
            udpClient.Close();
            udpClient = null;
        }
        
        if (listenThread != null && listenThread.IsAlive)
        {
            listenThread.Abort();
        }
    }
}