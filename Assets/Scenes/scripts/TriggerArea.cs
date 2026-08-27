using TMPro;
using UnityEngine;

public class TriggerArea : MonoBehaviour
{
    [Header("UI")]
    public TMP_Text textinfo; // arraste no Inspector

    [Header("Contexto de IA")]
    public string id_Area;
    [TextArea(3, 10)]
    public string areaTopics; // Tópicos específicos desta área
    
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    private void OnTriggerEnter(Collider other)
    {
        // Check if the object has a specific Tag
        if (other.CompareTag("Player"))
        {
            Debug.Log("The Player has entered the zone!");
            // Perform action (e.g., open door, play sound, damage player)
            if (textinfo != null)
                textinfo.text = "O usuário entrou na área de " + this.id_Area;
                
            MetaQuestOpenAIAssistant assistant = FindObjectOfType<MetaQuestOpenAIAssistant>();
            if (assistant != null)
            {
                assistant.SetCurrentLocation(this.id_Area, this.areaTopics);
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        // Check if the object has a specific Tag
        if (other.CompareTag("Player"))
        {
            Debug.Log("The Player has exited the zone!");
            // Perform action (e.g., open door, play sound, damage player)
            if (textinfo != null)
                textinfo.text = $"O jogador saiu da área";
                
            MetaQuestOpenAIAssistant assistant = FindObjectOfType<MetaQuestOpenAIAssistant>();
            if (assistant != null)
            {
                assistant.SetCurrentLocation(null, null);
            }
        }
    }
}