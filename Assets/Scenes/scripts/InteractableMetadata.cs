using UnityEngine;

/// <summary>
/// Anexe este script aos objetos 3D importantes do cenário (ex: painéis, motores, quadros).
/// A IA usará o texto preenchido aqui como contexto adicional se o usuário estiver olhando para o objeto.
/// </summary>
public class InteractableMetadata : MonoBehaviour
{
    [Header("Contexto para a Inteligência Artificial")]
    [Tooltip("Descreva o que é este objeto e informações relevantes para a IA saber quando o usuário olhar para ele.")]
    [TextArea(3, 10)]
    public string objectDescription = "Ex: Painel do Gerador Síncrono V2. Controla a excitação e tensão.";
}