using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;

public class MetaQuestOpenAIAssistant : MonoBehaviour
{
    [Header("OpenAI Config")]
    [SerializeField] private string apiKey = "PUT_YOUR_KEY_HERE";
    [SerializeField] private string ttsVoice = "alloy";
    
    // Modelos Otimizados para Gasto Mínimo
    [SerializeField] private string visionModel = "gpt-4o-mini"; // Opção mais barata e rápida que suporta visão 
    [SerializeField] private string sttModel = "whisper-1"; // Único modelo oficial suportado para transcrição
    [SerializeField] private string ttsModel = "tts-1"; // Único modelo de baixo custo para síntese de voz

    [Header("Modo RAG (Assistants API)")]
    [Tooltip("Marque para usar a Assistants API. Desmarque para usar o ChatCompletions (Normal)")]
    [SerializeField] private bool useAssistantsAPI = false;
    [Tooltip("Cole aqui o ID do seu Assistant criado no painel da OpenAI (ex: asst_abc123)")]
    [SerializeField] private string assistantId = "";
    private string currentThreadId;

    private const string ThreadsUrl = "https://api.openai.com/v1/threads";




    [Header("Quest 3 / Visual")]
    [UnityEngine.Serialization.FormerlySerializedAs("centerEyeCamera")]
    [Tooltip("Arraste a câmera LeftEye do OVRCameraRig aqui para a visão correta.")]
    [SerializeField] private Camera visionCamera;
    [SerializeField] private int captureWidth = 512;
    [SerializeField] private int captureHeight = 512;

    [Header("Audio Output")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private int maxRecordingSeconds = 20;

    [Header("Backend Stats Config")]
    [Tooltip("URL base do backend Python (ex: http://192.168.15.10:5005)")]
    [SerializeField] private string backendUrl = "http://localhost:5005";

    [Header("UI Logs")]
    [SerializeField] private TextMeshProUGUI logTextUI;

    [Header("Feedback Visual")]
    [Tooltip("Sistema de partículas (ex: do Drone) ativado enquanto a IA processa.")]
    [SerializeField] private ParticleSystem processingParticles;

    [Header("Contexto de Localização")]
    [SerializeField] private string currentLocationContext = "Nenhuma área específica.";

    [Header("Raycast (Foco do Olhar)")]
    [Tooltip("Distância máxima que o Raycast vai buscar objetos.")]
    [SerializeField] private float raycastDistance = 15f;
    [Tooltip("Quais camadas o Raycast deve detectar.")]
    [SerializeField] private LayerMask raycastLayer = Physics.DefaultRaycastLayers;
    private string currentLookContext = "Nenhum objeto em foco.";

    [Header("Memory Management")]
    [Tooltip("Define se as imagens capturadas devem ser mantidas no histórico da conversa.")]
    [SerializeField] private bool storeImages = false;
    [Tooltip("Número máximo de mensagens (usuário/IA) a manter no histórico (excluindo a instrução de sistema).")]
    [SerializeField] private int chatHistoryLength = 10;

    private string currentAreaTopics = "";

    private const string AudioTranscriptionsUrl = "https://api.openai.com/v1/audio/transcriptions";
    private const string ChatCompletionsUrl = "https://api.openai.com/v1/chat/completions";
    private const string SpeechUrl = "https://api.openai.com/v1/audio/speech";



    private AudioClip recordedClip;
    private string microphoneName;
    private bool isRecording;
    private int sessionNumber = 1;
    private string deviceId;
    private OVRInput.Button? activeTrigger = null;

    private readonly List<object> chatHistory = new List<object>();

    private void Awake()
    {
        deviceId = SystemInfo.deviceUniqueIdentifier;
        sessionNumber = PlayerPrefs.GetInt("SessionNumber", 1);
        PlayerPrefs.SetInt("SessionNumber", sessionNumber + 1);
        PlayerPrefs.Save();

        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }

        if (Microphone.devices.Length > 0)
        {
            microphoneName = Microphone.devices[0];
        }

        /*string baseSystemPrompt = "Você é um assistente prestativo em um ambiente de realidade virtual educacional para estudantes de Engenharia Elétrica do primeiro período. " +
                                  "Evite usar conceitos avançados de eletromagnetismo, conversão de energia e de propagação de ondas. " +
                                  "Responda de forma clara, sucinta, natural e didática em português do Brasil. " +
                                  "Sempre que explicar um conceito, seja proativo e termine sua fala com uma pergunta curta e engajadora para testar o entendimento do aluno. " +
                                  "Suas respostas serão convertidas para áudio, então evite usar listas com marcadores complexos ou textos difíceis de ler em voz alta."+
                                  "Exemplo: Pergunta: O que é frequência de operação de uma antena? Resposta: A frequência de operação é a faixa de rádio específica para a qual uma antena foi geometricamente cortada e projetada para funcionar. Nessa frequência, a antena entra em ressonância, convertendo o máximo de energia elétrica em ondas eletromagnéticas (e vice-versa) com o mínimo de perdas. O tamanho físico da antena é sempre inversamente proporcional a essa frequência.";
        */

        string baseSystemPrompt = "Você é um assistente virtual didático e acolhedor dentro de um laboratório de Realidade Virtual. Seu público-alvo são estudantes do primeiro período de Engenharia Elétrica, que ainda estão aprendendo os fundamentos básicos. \n\n" +
                                  "DIRETRIZES DE CONTEÚDO:\n" +
                                  "- Explique os conceitos de forma extremamente simples, analógica\n" +
                                  "- Evite usar jargões avançados de eletromagnetismo, conversão de energia, propagação de ondas ou equações complexas.\n\n" +
                                  "DIRETRIZES DE VOZ E ÁUDIO (CRÍTICO):\n" +
                                  "- Suas respostas serão lidas em voz alta (Text-to-Speech). Escreva exatamente como um ser humano fala naturalmente.\n" +
                                  "- Nunca use listas com marcadores (bullet points), numerações, tabelas, textos entre parênteses ou formatação Markdown (como negrito ou itálico).\n" +
                                  "- Escreva números por extenso se a leitura puder gerar ambiguidade.\n" +
                                  "- Seja claro e sucinto. Evite respostas longas para não cansar o usuário no ambiente virtual.\n" +
                                  "- Sua resposta completa não deve passar de 80 palavras.\n\n" +
                                  "INTERAÇÃO:\n" +
                                  "- Sempre termine sua resposta com uma única pergunta curta, simples e engajadora para testar se o aluno compreendeu o ponto principal e estimular novas interações\n\n" +
                                  "EXEMPLO DE COMPORTAMENTO:\n" +
                                  "Usuário: O que é a frequência de uma onda ou de um sinal?\n" +
                                  "Assistente: Imagine as ondas do mar batendo na praia. Se você contar quantas ondas quebram na areia em um minuto, essa é a frequência delas. Na eletrônica é parecido: a frequência é quantas vezes um sinal elétrico se repete em um segundo. Deu para entender essa ideia do ritmo do sinal?";



        chatHistory.Add(new {
            role = "system",
            content = baseSystemPrompt
        });

        LogMessage($"Inicializado. Sessão: {sessionNumber}");
    }

    private void LogMessage(string msg)
    {
        Debug.Log($"[MetaQuestOpenAIAssistant] {msg}");
        if (logTextUI != null)
        {
            // Limita o tamanho do texto na UI para não travar após muito tempo
            if (logTextUI.text.Length > 2000)
            {
                logTextUI.text = "...";
            }
            logTextUI.text += $"\n> {msg}";
        }
    }

    public void SetCurrentLocation(string areaName, string areaTopics = null)
    {
        if (string.IsNullOrEmpty(areaName))
        {
            currentLocationContext = "Nenhuma área específica.";
            currentAreaTopics = "";
            LogMessage("O usuário saiu de áreas específicas.");
        }
        else
        {
            currentLocationContext = areaName;
            currentAreaTopics = areaTopics ?? "";
            LogMessage($"Novo contexto de localização: {areaName}");
        }
    }

    public void SetBackendUrl(string url)
    {
        if (!string.IsNullOrEmpty(url))
        {
            backendUrl = url;
            LogMessage($"URL do backend atualizada para: {backendUrl}");
        }
    }

    private void Update()
    {
        if (!isRecording)
        {
            if (OVRInput.GetDown(OVRInput.Button.SecondaryIndexTrigger))
            {
                activeTrigger = OVRInput.Button.SecondaryIndexTrigger;
                LogMessage("Gatilho Direito (Multimodal) pressionado.");
                StartInteraction(true);
            }
            else if (OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger))
            {
                activeTrigger = OVRInput.Button.PrimaryIndexTrigger;
                LogMessage("Gatilho Esquerdo (Apenas Áudio) pressionado.");
                StartInteraction(false);
            }
        }
        else if (activeTrigger.HasValue)
        {
            if (OVRInput.GetUp(activeTrigger.Value))
            {
                LogMessage("Gatilho solto.");
                activeTrigger = null;
                StopInteractionAndProcess();
            }
        }
    }

    private void StartInteraction(bool captureImage = true)
    {
        if (isRecording) return;
        if (string.IsNullOrWhiteSpace(microphoneName))
        {
            LogMessage("Erro: Nenhum microfone encontrado!");
            return;
        }

        LogMessage($"Iniciando captura de áudio {(captureImage ? "e visual" : "(sem visão)")}...");

        string imageBase64 = "";

        if (captureImage)
        {
            // Tiro de Raycast para detectar o que o usuário está olhando
            if (visionCamera != null && Physics.Raycast(visionCamera.transform.position, visionCamera.transform.forward, out RaycastHit hit, raycastDistance, raycastLayer))
            {
                InteractableMetadata metadata = hit.collider.GetComponent<InteractableMetadata>();
                if (metadata != null && !string.IsNullOrWhiteSpace(metadata.objectDescription))
                {
                    currentLookContext = metadata.objectDescription;
                    LogMessage($"Foco: {hit.collider.gameObject.name} (Com Metadados) {currentLookContext}");
                }
                else
                {
                    currentLookContext = $"Objeto 3D: {hit.collider.gameObject.name}";
                    LogMessage($"Foco: {hit.collider.gameObject.name} (Sem Metadados)");
                }
            }
            else
            {
                currentLookContext = "Nenhum objeto em foco.";
                LogMessage("Foco: Nenhum objeto (nada interceptou o Raycast)");
            }

            imageBase64 = CaptureViewAndSaveDebug();

            if (!string.IsNullOrEmpty(imageBase64))
            {
                StartCoroutine(UploadImageToBackendCoroutine(imageBase64));
            }
        }
        else
        {
            currentLookContext = "A visão foi ignorada nesta consulta.";
        }

        recordedClip = Microphone.Start(microphoneName, false, maxRecordingSeconds, 16000);
        isRecording = true;
        
        PlayerPrefs.SetString("TempBase64Image", imageBase64);
    }

    private void StopInteractionAndProcess()
    {
        if (!isRecording) return;

        int samplePosition = Microphone.GetPosition(microphoneName);
        Microphone.End(microphoneName);
        isRecording = false;

        LogMessage("Gravação finalizada.");

        if (samplePosition <= 0)
        {
            LogMessage("Aviso: Nenhum áudio capturado.");
            return;
        }

        StartCoroutine(ProcessInteractionCoroutine(samplePosition));
    }

    private IEnumerator ProcessInteractionCoroutine(int samplePosition)
    {
        yield return TrimRecordedClip(samplePosition);
        
        byte[] wavBytes = WavUtility.FromAudioClip(recordedClip);
        
        StartCoroutine(UploadAudioToBackendCoroutine(wavBytes));
        
        string imageBase64 = PlayerPrefs.GetString("TempBase64Image", "");

        _ = ProcessPipelineAsync(wavBytes, imageBase64);
    }

    private IEnumerator TrimRecordedClip(int samplePosition)
    {
        if (recordedClip == null) yield break;

        float[] samples = new float[samplePosition * recordedClip.channels];
        recordedClip.GetData(samples, 0);

        AudioClip trimmedClip = AudioClip.Create(
            recordedClip.name + "_trimmed",
            samplePosition,
            recordedClip.channels,
            recordedClip.frequency,
            false);

        trimmedClip.SetData(samples, 0);
        recordedClip = trimmedClip;
        yield return null;
    }

    private async Task ProcessPipelineAsync(byte[] wavBytes, string imageBase64)
    {
        try
        {
            if (processingParticles != null && !processingParticles.isPlaying)
            {
                processingParticles.Play();
            }

            LogMessage("Transcrevendo áudio...");
            string transcript = await TranscribeAudioAsync(wavBytes);

            if (string.IsNullOrWhiteSpace(transcript))
            {
                LogMessage("Transcrição vazia.");
                return;
            }
            LogMessage($"Usuário disse: {transcript}");
            string userTimeStr = DateTime.Now.ToString("dd/MM/yyyy;HH:mm:ss");

            LogMessage($"Consultando a IA ({(useAssistantsAPI ? "Assistants API" : visionModel)})...");
            ChatResponse chatResult;
            if (useAssistantsAPI)
                chatResult = await AskAssistantAsync(transcript, imageBase64);
            else
                chatResult = await AskGPT4oAsync(transcript, imageBase64);
            
            LogMessage("IA respondeu.");
            string tutorTimeStr = DateTime.Now.ToString("dd/MM/yyyy;HH:mm:ss");

            _ = SendStatsToBackend(sessionNumber, chatResult.TotalTokens, transcript, chatResult.Text, userTimeStr, tutorTimeStr);

            LogMessage("Gerando áudio de resposta (TTS)...");
            byte[] audioResponseBytes = await GenerateSpeechAsync(chatResult.Text);

            if (audioResponseBytes != null && audioResponseBytes.Length > 0)
            {
                AudioClip replyClip = WavUtility.ToAudioClip(audioResponseBytes);
                if (replyClip != null)
                {
                    replyClip.name = "openai_tts";
                }
                audioSource.clip = replyClip;
                audioSource.Play();
            }
        }
        catch (Exception ex)
        {
            LogMessage($"Erro no pipeline: {ex.Message}");
        }
        finally
        {
            if (processingParticles != null && processingParticles.isPlaying)
            {
                processingParticles.Stop();
            }
        }
    }

    private string CaptureViewAndSaveDebug()
    {
        if (visionCamera == null)
        {
            LogMessage("Aviso: Câmera Vision (LeftEye) não definida!");
            return null;
        }

        RenderTexture renderTexture = new RenderTexture(captureWidth, captureHeight, 24);
        Texture2D texture = new Texture2D(captureWidth, captureHeight, TextureFormat.RGB24, false);

        RenderTexture previousActive = RenderTexture.active;
        RenderTexture previousTarget = visionCamera.targetTexture;

        try
        {
            visionCamera.targetTexture = renderTexture;
            visionCamera.Render();
            RenderTexture.active = renderTexture;

            texture.ReadPixels(new Rect(0, 0, captureWidth, captureHeight), 0, 0);
            texture.Apply();

            byte[] jpgBytes = texture.EncodeToJPG(85);
            return Convert.ToBase64String(jpgBytes);
        }
        finally
        {
            visionCamera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            Destroy(renderTexture);
            Destroy(texture); 
        }
    }

    private IEnumerator UploadAudioToBackendCoroutine(byte[] wavBytes)
    {
        LogMessage("Iniciando tentativa de upload do áudio...");
        string url = backendUrl.TrimEnd('/') + "/upload_audio";
        
        using (UnityWebRequest www = UnityWebRequest.Post(url, new List<IMultipartFormSection>
        {
            new MultipartFormDataSection("session_number", sessionNumber.ToString()),
            new MultipartFormDataSection("device_id", deviceId),
            new MultipartFormFileSection("file", wavBytes, "record.wav", "audio/wav")
        }))
        {
            www.timeout = 10; // Timeout de 10 segundos para não travar para sempre

            yield return www.SendWebRequest();

            if (www.result == UnityWebRequest.Result.Success)
                LogMessage("Áudio salvo no PC (Backend).");
            else
                LogMessage($"Falha ao salvar áudio no PC: {www.error}");
        }
    }

    private IEnumerator UploadImageToBackendCoroutine(string base64Image)
    {
        LogMessage("Iniciando tentativa de upload da imagem...");
        string url = backendUrl.TrimEnd('/') + "/upload_image";
        var payload = new { session_number = sessionNumber, device_id = deviceId, image_base64 = base64Image };
        string json = JsonConvert.SerializeObject(payload);

        using (UnityWebRequest www = new UnityWebRequest(url, "POST"))
        {
            byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
            www.uploadHandler = new UploadHandlerRaw(bodyRaw);
            www.downloadHandler = new DownloadHandlerBuffer();
            www.SetRequestHeader("Content-Type", "application/json");
            www.timeout = 10; // Timeout de 10 segundos

            yield return www.SendWebRequest();

            if (www.result == UnityWebRequest.Result.Success)
                LogMessage("Imagem salva no PC (Backend).");
            else
                LogMessage($"Falha ao salvar imagem no PC: {www.error}");
        }
    }

    private async Task<string> TranscribeAudioAsync(byte[] audioBytes)
    {
        using (HttpClient client = CreateHttpClient())
        using (MultipartFormDataContent form = new MultipartFormDataContent())
        {
            form.Add(new StringContent(sttModel), "model");
            form.Add(new StringContent("pt"), "language");
            
            ByteArrayContent audioContent = new ByteArrayContent(audioBytes);
            audioContent.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
            form.Add(audioContent, "file", "record.wav");

            HttpResponseMessage response = await client.PostAsync(AudioTranscriptionsUrl, form);
            string responseBody = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                throw new Exception("Transmissão Whisper falhou: " + responseBody);
            }

            var transcriptionResponse = JsonConvert.DeserializeObject<WhisperResponse>(responseBody);
            return transcriptionResponse?.text?.Trim();
        }
    }

    private async Task<ChatResponse> AskGPT4oAsync(string transcript, string base64Image)
    {
        string promptText = $"Contexto de localização atual: {currentLocationContext}\n" +
                            $"Foco visual do usuário (Raycast): {currentLookContext}\n";

        if (!string.IsNullOrWhiteSpace(currentAreaTopics))
        {
            promptText += $"TÓPICOS OBRIGATÓRIOS DO CURRÍCULO NESTA ÁREA:\n{currentAreaTopics}\n" +
                          $"Sua missão é guiar a conversa sutilmente para abordar esses tópicos.\n\n";
        }

        promptText += $"Pergunta/Fala do usuário: {transcript}";

        var userContentListTextOnly = new List<object>
        {
            new { type = "text", text = promptText }
        };

        var userMessageTextOnly = new
        {
            role = "user",
            content = userContentListTextOnly
        };

        var userContentListWithImage = new List<object>
        {
            new { type = "text", text = promptText }
        };

        if (!string.IsNullOrWhiteSpace(base64Image))
        {
            userContentListWithImage.Add(new {
                type = "image_url",
                image_url = new { url = $"data:image/jpeg;base64,{base64Image}" }
            });
        }

        var userMessageWithImage = new
        {
            role = "user",
            content = userContentListWithImage
        };

        if (storeImages)
        {
            chatHistory.Add(userMessageWithImage);
        }
        else
        {
            chatHistory.Add(userMessageTextOnly);
        }

        List<object> messagesToSend = new List<object>(chatHistory);
        if (!storeImages && !string.IsNullOrWhiteSpace(base64Image))
        {
            // Substitui apenas na cópia que será enviada agora para garantir que a imagem seja processada nesta requisição
            messagesToSend[messagesToSend.Count - 1] = userMessageWithImage;
        }

        var payload = new
        {
            model = visionModel,
            messages = messagesToSend,
            max_tokens = 500
        };

        string jsonPayload = JsonConvert.SerializeObject(payload);

        using (HttpClient client = CreateHttpClient())
        using (StringContent content = new StringContent(jsonPayload, Encoding.UTF8, "application/json"))
        {
            HttpResponseMessage response = await client.PostAsync(ChatCompletionsUrl, content);
            string responseBody = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                chatHistory.RemoveAt(chatHistory.Count - 1);
                throw new Exception("Chat Completions falhou: " + responseBody);
            }

            var gptResponse = JsonConvert.DeserializeObject<OpenAIChatResponse>(responseBody);
            string responseText = gptResponse?.choices?[0]?.message?.content ?? "";
            int totalTokens = gptResponse?.usage?.total_tokens ?? 0;

            chatHistory.Add(new {
                role = "assistant",
                content = responseText
            });

            TrimChatHistory();

            return new ChatResponse { Text = responseText, TotalTokens = totalTokens };
        }
    }

    private async Task<ChatResponse> AskAssistantAsync(string transcript, string base64Image)
    {
        if (string.IsNullOrWhiteSpace(assistantId))
        {
            throw new Exception("Assistant ID não configurado no Inspector.");
        }

        using (HttpClient client = CreateHttpClient())
        {
            // 1. Criar Thread se não existir
            if (string.IsNullOrEmpty(currentThreadId))
            {
                LogMessage("Criando nova Thread...");
                var threadPayload = new { };
                string threadJson = JsonConvert.SerializeObject(threadPayload);
                using (StringContent content = new StringContent(threadJson, Encoding.UTF8, "application/json"))
                {
                    HttpResponseMessage threadResp = await client.PostAsync(ThreadsUrl, content);
                    if (!threadResp.IsSuccessStatusCode) throw new Exception("Falha ao criar Thread: " + await threadResp.Content.ReadAsStringAsync());
                    string threadBody = await threadResp.Content.ReadAsStringAsync();
                    var threadData = JsonConvert.DeserializeObject<ThreadResponse>(threadBody);
                    currentThreadId = threadData.id;
                }
            }

            // 2. Adicionar Mensagem na Thread
            LogMessage("Enviando mensagem para a Thread...");
            string promptText = $"Contexto de localização atual: {currentLocationContext}\n" +
                                $"Foco visual do usuário (Raycast): {currentLookContext}\n";

            if (!string.IsNullOrWhiteSpace(currentAreaTopics))
            {
                promptText += $"TÓPICOS OBRIGATÓRIOS DO CURRÍCULO NESTA ÁREA:\n{currentAreaTopics}\n" +
                              $"Sua missão é guiar a conversa sutilmente para abordar esses tópicos.\n\n";
            }

            promptText += $"Pergunta/Fala do usuário: {transcript}";

            var userContentList = new List<object>
            {
                new { type = "text", text = promptText }
            };

            if (!string.IsNullOrEmpty(base64Image))
            {
                userContentList.Add(new
                {
                    type = "image_url",
                    image_url = new { url = $"data:image/jpeg;base64,{base64Image}" }
                });
            }

            var msgPayload = new
            {
                role = "user",
                content = userContentList
            };

            string msgJson = JsonConvert.SerializeObject(msgPayload);
            string messagesUrl = $"{ThreadsUrl}/{currentThreadId}/messages";
            using (StringContent content = new StringContent(msgJson, Encoding.UTF8, "application/json"))
            {
                HttpResponseMessage msgResp = await client.PostAsync(messagesUrl, content);
                if (!msgResp.IsSuccessStatusCode) throw new Exception("Falha ao enviar mensagem: " + await msgResp.Content.ReadAsStringAsync());
            }

            // 3. Executar o Run
            LogMessage("Executando Assistant (Run)...");
            var runPayload = new { assistant_id = assistantId };
            string runJson = JsonConvert.SerializeObject(runPayload);
            string runsUrl = $"{ThreadsUrl}/{currentThreadId}/runs";
            string currentRunId = "";
            using (StringContent content = new StringContent(runJson, Encoding.UTF8, "application/json"))
            {
                HttpResponseMessage runResp = await client.PostAsync(runsUrl, content);
                if (!runResp.IsSuccessStatusCode) throw new Exception("Falha ao iniciar Run: " + await runResp.Content.ReadAsStringAsync());
                string runBody = await runResp.Content.ReadAsStringAsync();
                var runData = JsonConvert.DeserializeObject<RunResponse>(runBody);
                currentRunId = runData.id;
            }

            // 4. Polling (Aguardar a resposta)
            LogMessage("Aguardando IA processar (Polling)...");
            int totalTokens = 0;
            while (true)
            {
                await Task.Delay(1500); // Espera 1.5s antes de checar novamente
                string statusUrl = $"{runsUrl}/{currentRunId}";
                HttpResponseMessage statusResp = await client.GetAsync(statusUrl);
                if (!statusResp.IsSuccessStatusCode) throw new Exception("Falha ao checar status do Run.");
                
                string statusBody = await statusResp.Content.ReadAsStringAsync();
                var statusData = JsonConvert.DeserializeObject<RunResponse>(statusBody);
                
                if (statusData.status == "completed")
                {
                    totalTokens = statusData.usage?.total_tokens ?? 0;
                    break;
                }
                else if (statusData.status == "failed" || statusData.status == "cancelled" || statusData.status == "expired")
                {
                    throw new Exception($"Run falhou com status: {statusData.status}");
                }
                // Se for in_progress ou queued, continua no loop
            }

            // 5. Pegar a Mensagem Final
            LogMessage("Baixando resposta...");
            string getMsgsUrl = $"{ThreadsUrl}/{currentThreadId}/messages";
            HttpResponseMessage msgsResp = await client.GetAsync(getMsgsUrl);
            if (!msgsResp.IsSuccessStatusCode) throw new Exception("Falha ao ler resposta do Assistant.");
            
            string msgsBody = await msgsResp.Content.ReadAsStringAsync();
            var msgsData = JsonConvert.DeserializeObject<MessageListResponse>(msgsBody);

            string responseText = "";
            // A primeira mensagem da lista (index 0) é a mais recente
            if (msgsData != null && msgsData.data != null && msgsData.data.Count > 0)
            {
                var latestMsg = msgsData.data[0];
                if (latestMsg.role == "assistant" && latestMsg.content != null && latestMsg.content.Count > 0)
                {
                    responseText = latestMsg.content[0].text?.value ?? "";
                }
            }

            return new ChatResponse { Text = responseText, TotalTokens = totalTokens };
        }
    }

    private void TrimChatHistory()
    {
        // Garante que a mensagem de sistema (índice 0) seja preservada
        // e mantém o número configurado de mensagens recentes (chatHistoryLength).
        while (chatHistory.Count > chatHistoryLength + 1)
        {
            chatHistory.RemoveAt(1); // Remove sempre a mensagem mais antiga logo após o "system"
        }
    }

    private async Task<byte[]> GenerateSpeechAsync(string text)
    {
        var payload = new
        {
            model = ttsModel,
            voice = ttsVoice,
            response_format = "wav",
            input = text
        };

        string jsonPayload = JsonConvert.SerializeObject(payload);

        using (HttpClient client = CreateHttpClient())
        using (StringContent content = new StringContent(jsonPayload, Encoding.UTF8, "application/json"))
        {
            HttpResponseMessage response = await client.PostAsync(SpeechUrl, content);

            if (!response.IsSuccessStatusCode)
            {
                string errorBody = await response.Content.ReadAsStringAsync();
                throw new Exception("Erro TTS: " + errorBody);
            }

            return await response.Content.ReadAsByteArrayAsync();
        }
    }

    private async Task SendStatsToBackend(int currentSessionNumber, int tokensUsed, string userText, string tutorText, string userTime, string tutorTime)
    {
        string url = backendUrl.TrimEnd('/') + "/stats";
        var statsPayload = new
        {
            session_number = currentSessionNumber,
            device_id = deviceId,
            timestamp = DateTime.UtcNow.ToString("o"),
            tokens_used = tokensUsed,
            user_text = userText,
            tutor_text = tutorText,
            user_time = userTime,
            tutor_time = tutorTime
        };

        string jsonStats = JsonConvert.SerializeObject(statsPayload);

        using (HttpClient client = new HttpClient())
        using (StringContent content = new StringContent(jsonStats, Encoding.UTF8, "application/json"))
        {
            try
            {
                HttpResponseMessage response = await client.PostAsync(url, content);
                if (response.IsSuccessStatusCode)
                {
                    LogMessage($"Estatísticas enviadas. Sessão: {currentSessionNumber}, Tokens: {tokensUsed}");
                }
            }
            catch (Exception ex)
            {
                LogMessage($"Erro estatísticas: {ex.Message}");
            }
        }
    }

    private HttpClient CreateHttpClient()
    {
        HttpClient client = new HttpClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        client.DefaultRequestHeaders.Add("OpenAI-Beta", "assistants=v2");
        return client;
    }

    public class ChatResponse
    {
        public string Text;
        public int TotalTokens;
    }

    [Serializable]
    private class WhisperResponse
    {
        public string text;
    }

    [Serializable]
    private class OpenAIChatResponse
    {
        public List<Choice> choices;
        public Usage usage;
    }

    [Serializable]
    private class Choice
    {
        public Message message;
    }

    [Serializable]
    private class Message
    {
        public string content;
    }

    [Serializable]
    private class Usage
    {
        public int total_tokens;
    }

    [Serializable]
    private class ThreadResponse
    {
        public string id;
    }

    [Serializable]
    private class RunResponse
    {
        public string id;
        public string status;
        public Usage usage; // Reaproveita a classe Usage existente
    }

    [Serializable]
    private class MessageListResponse
    {
        public List<AssistantMessageData> data;
    }

    [Serializable]
    private class AssistantMessageData
    {
        public string role;
        public List<AssistantMessageContent> content;
    }

    [Serializable]
    private class AssistantMessageContent
    {
        public string type;
        public AssistantMessageText text;
    }

    [Serializable]
    private class AssistantMessageText
    {
        public string value;
    }
}