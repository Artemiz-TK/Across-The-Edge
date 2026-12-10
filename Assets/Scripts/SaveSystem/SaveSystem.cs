using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class SaveSystem : MonoBehaviour
{
    private static SaveSystem s_Instance;

    [Serializable]
    public struct CollectedCoinData
    {
        public string SceneName;
        public string CoinId;
    }

    [Serializable]
    public struct SaveContext
    {
        public bool HasCompletedTutorial;
        public string SceneName;

        public List<string> CompletedDialogueIds;

        public List<CollectedCoinData> CollectedCoins;
    }

    [Header("Scene Configuration")]
    [SerializeField] private string m_FirstTutorialSceneName = "Tutorial1";
    [SerializeField] private string m_FirstGameplaySceneName = "Fase1";

    // [SerializeField] private string m_MainMenuSceneName = "Menu";

    [SerializeField]
    private List<string> m_GameplaySceneNames = new()
    {
        "Fase1",
        "Fase2"
    };

    private SaveContext m_SaveContext;
    private bool m_HasSave;

    public static SaveSystem Singleton => s_Instance;

    public bool HasSave => m_HasSave;
    public bool HasCompletedTutorial => m_SaveContext.HasCompletedTutorial;
    public SaveContext CurrentSave => m_SaveContext;

    private string SavePath =>
        Path.Combine(Application.persistentDataPath, "across_the_edge.save");
    
    public event Action OnSaveDeleted;
    public event Action OnCampaignProgressReset;
    public static event Action<SaveSystem> OnInstanceReady;

    private void Awake()
    {
        if (s_Instance != null && s_Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        s_Instance = this;
        DontDestroyOnLoad(gameObject);

        LoadFromDisk();

        // Notifica os sistemas que dependem do SaveSystem.
        OnInstanceReady?.Invoke(this);
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void OnDestroy()
    {
        if (s_Instance == this)
            s_Instance = null;
    }

    // --------------------------------------------------
    // NEW GAME
    // --------------------------------------------------

    public bool BeginNewGame()
    {
        if (string.IsNullOrWhiteSpace(m_FirstTutorialSceneName) ||
            !Application.CanStreamedLevelBeLoaded(m_FirstTutorialSceneName))
        {
            Debug.LogError(
                "SaveSystem: a primeira cena do tutorial não está disponível.",
                this
            );

            return false;
        }

        if (!IsGameplayScene(m_FirstGameplaySceneName))
        {
            Debug.LogError(
                "SaveSystem: a primeira fase real precisa estar cadastrada " +
                "em Gameplay Scene Names.",
                this
            );

            return false;
        }

        // Exclui o progresso anterior da memória e do disco.
        if (!DeleteSave())
            return false;

        m_SaveContext = new SaveContext
        {
            HasCompletedTutorial = false,
            SceneName = m_FirstTutorialSceneName,
            CompletedDialogueIds = new List<string>(),
            CollectedCoins = new List<CollectedCoinData>()
        };

        return SaveToDisk();
    }

    public bool RestartCampaignAtFirstPhase()
    {
        if (string.IsNullOrWhiteSpace(m_FirstGameplaySceneName) ||
            !IsGameplayScene(m_FirstGameplaySceneName) ||
            !Application.CanStreamedLevelBeLoaded(m_FirstGameplaySceneName))
        {
            Debug.LogError(
                "SaveSystem: a primeira fase não está configurada " +
                "corretamente para reiniciar a campanha.",
                this
            );

            return false;
        }

        SaveContext previousContext = m_SaveContext;
        bool hadPreviousSave = m_HasSave;

        // Cria um novo progresso, preservando a conclusão do tutorial.
        m_SaveContext = new SaveContext
        {
            HasCompletedTutorial = true,
            SceneName = m_FirstGameplaySceneName,
            CompletedDialogueIds = new List<string>(),
            CollectedCoins = new List<CollectedCoinData>()
        };

        if (!SaveToDisk())
        {
            m_SaveContext = previousContext;
            m_HasSave = hadPreviousSave;

            return false;
        }

        // Notifica os sistemas que mantêm progresso em memória.
        OnCampaignProgressReset?.Invoke();

        return true;
    }

    // --------------------------------------------------
    // SCENE PROGRESSION
    // --------------------------------------------------

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Somente cenas carregadas como Single podem atualizar o progresso.
        if (mode != LoadSceneMode.Single)
            return;

        if (!m_HasSave)
            return;

        // Ignora Splash, Menu, GUI, tutoriais e qualquer outra cena
        // que não esteja cadastrada como gameplay.
        if (!IsGameplayScene(scene.name))
            return;

        // Enquanto os tutoriais não terminarem, o save permanece
        // apontando para o primeiro tutorial.
        if (!m_SaveContext.HasCompletedTutorial)
        {
            // Somente a primeira fase real conclui o tutorial.
            if (scene.name != m_FirstGameplaySceneName)
                return;

            m_SaveContext.HasCompletedTutorial = true;
        }

        // A partir daqui, somente fases reais atualizam o destino.
        m_SaveContext.SceneName = scene.name;

        SaveToDisk();
    }
    
    // --------------------------------------------------
    // CHECKS
    // --------------------------------------------------

    private bool IsGameplayScene(string sceneName)
    {
        return !string.IsNullOrWhiteSpace(sceneName) &&
               m_GameplaySceneNames != null &&
               m_GameplaySceneNames.Contains(sceneName);
    }

    // --------------------------------------------------
    // LOAD / SAVE
    // --------------------------------------------------

    private bool SaveToDisk()
    {
        try
        {
            string json = JsonUtility.ToJson(m_SaveContext);
            string encrypted = CryptographBehaviour.Encrypt(json);

            Directory.CreateDirectory(Application.persistentDataPath);

            string temporaryPath = SavePath + ".tmp";

            File.WriteAllText(
                temporaryPath,
                encrypted,
                Encoding.UTF8
            );

            // Substitui o arquivo anterior.
            if (File.Exists(SavePath))
                File.Delete(SavePath);

            File.Move(temporaryPath, SavePath);

            m_HasSave = true;

            return true;
        }
        catch (Exception exception)
        {
            m_HasSave = false;
            Debug.LogException(exception, this);
            return false;
        }
    }

    private void LoadFromDisk()
    {
        m_HasSave = false;

        if (!File.Exists(SavePath))
            return;

        try
        {
            string encrypted = File.ReadAllText(SavePath, Encoding.UTF8);
            string json = CryptographBehaviour.Decrypt(encrypted);

            SaveContext loadedContext =
                JsonUtility.FromJson<SaveContext>(json);

            bool needsRepair = false;

            // Compatibilidade com saves criados antes da persistência dos diálogos.
            if (loadedContext.CompletedDialogueIds == null)
            {
                loadedContext.CompletedDialogueIds = new List<string>();
                loadedContext.CollectedCoins = new List<CollectedCoinData>();
                needsRepair = true;
            }

            if (!loadedContext.HasCompletedTutorial)
            {
                // Um jogo que ainda não concluiu o tutorial sempre retorna
                // ao primeiro tutorial.
                if (loadedContext.SceneName != m_FirstTutorialSceneName)
                    needsRepair = true;

                loadedContext.SceneName = m_FirstTutorialSceneName;
            }
            else if (!IsGameplayScene(loadedContext.SceneName))
            {
                // Recupera saves antigos cujo destino foi sobrescrito
                // por uma cena intermediária, como Splash.
                loadedContext.SceneName = m_FirstGameplaySceneName;
                needsRepair = true;
            }
            
            if (string.IsNullOrWhiteSpace(loadedContext.SceneName))
            {
                throw new InvalidDataException(
                    "O arquivo de save não contém um nome de cena válido."
                );
            }

            if (!Application.CanStreamedLevelBeLoaded(loadedContext.SceneName))
            {
                throw new InvalidDataException(
                    $"A cena salva '{loadedContext.SceneName}' " +
                    "não está disponível nas Build Settings."
                );
            }

            m_SaveContext = loadedContext;
            m_HasSave = true;

            if (needsRepair)
            {
                SaveToDisk();
            }
        }
        catch (Exception exception)
        {
            m_SaveContext = default;
            m_HasSave = false;
            Debug.LogException(exception, this);
        }
    }

    // -------------------------------------------
    // DELETATION
    // -------------------------------------------
    
    public bool DeleteSave()
    {
        try
        {
            if (File.Exists(SavePath))
                File.Delete(SavePath);

            string temporaryPath = SavePath + ".tmp";

            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);

            m_SaveContext = default;
            m_HasSave = false;

            OnSaveDeleted?.Invoke();

            return true;
        }
        catch (Exception exception)
        {
            Debug.LogException(exception, this);
            return false;
        }
    }

    // --------------------------------------
    // ACCESSORS
    // --------------------------------------

    public bool HasCollectedCoin(string sceneName, string coinId)
    {
        if (string.IsNullOrWhiteSpace(sceneName) ||
            string.IsNullOrWhiteSpace(coinId) ||
            m_SaveContext.CollectedCoins == null)
        {
            return false;
        }

        foreach (CollectedCoinData coin in m_SaveContext.CollectedCoins)
        {
            if (coin.SceneName == sceneName &&
                coin.CoinId == coinId)
            {
                return true;
            }
        }

        return false;
    }

    public int GetCollectedCoinCount(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName) ||
            m_SaveContext.CollectedCoins == null)
        {
            return 0;
        }

        HashSet<string> uniqueCoinIds = new();

        foreach (CollectedCoinData coin in m_SaveContext.CollectedCoins)
        {
            if (coin.SceneName == sceneName &&
                !string.IsNullOrWhiteSpace(coin.CoinId))
            {
                uniqueCoinIds.Add(coin.CoinId);
            }
        }

        return uniqueCoinIds.Count;
    }

    public bool RegisterCollectedCoin(string sceneName, string coinId)
    {
        if (!m_HasSave ||
            string.IsNullOrWhiteSpace(sceneName) ||
            string.IsNullOrWhiteSpace(coinId))
        {
            return false;
        }

        if (HasCollectedCoin(sceneName, coinId))
            return true;

        if (m_SaveContext.CollectedCoins == null)
            m_SaveContext.CollectedCoins = new List<CollectedCoinData>();

        m_SaveContext.CollectedCoins.Add(new CollectedCoinData
        {
            SceneName = sceneName,
            CoinId = coinId
        });

        if (SaveToDisk())
            return true;

        m_SaveContext.CollectedCoins.RemoveAll(
            coin => coin.SceneName == sceneName &&
                    coin.CoinId == coinId
        );

        return false;
    }

    public bool ClearCollectedCoinsForScene(string sceneName)
    {
        if (!m_HasSave || string.IsNullOrWhiteSpace(sceneName))
            return false;

        if (m_SaveContext.CollectedCoins == null)
            return true;

        List<CollectedCoinData> previousCoins =
            m_SaveContext.CollectedCoins;

        m_SaveContext.CollectedCoins = previousCoins.FindAll(
            coin => coin.SceneName != sceneName
        );

        if (previousCoins.Count == m_SaveContext.CollectedCoins.Count)
            return true;

        if (SaveToDisk())
            return true;

        m_SaveContext.CollectedCoins = previousCoins;
        return false;
    }

    public bool SaveCompletedDialogueIds(
        IEnumerable<string> dialogueIds)
    {
        if (!m_HasSave)
            return false;

        List<string> savedIds = new();

        if (dialogueIds != null)
        {
            foreach (string dialogueId in dialogueIds)
            {
                if (string.IsNullOrWhiteSpace(dialogueId))
                    continue;

                if (!savedIds.Contains(dialogueId))
                    savedIds.Add(dialogueId);
            }
        }

        m_SaveContext.CompletedDialogueIds = savedIds;

        return SaveToDisk();
    }

    public bool TryGetSave(out SaveContext context)
    {
        context = m_SaveContext;
        return m_HasSave;
    }

    // --------------------------------------------------
    // CRYPTOGRAPHY
    // --------------------------------------------------

    private static class CryptographBehaviour
    {
        // Troque esta frase por uma exclusiva do seu projeto.
        // Isso dificulta a edição casual do arquivo, mas não impede
        // que alguém extraia a chave de um jogo distribuído.
        private const string SecretPhrase =
            "AcrossTheEdge_Save_Key_ChangeThis_2026";

        private const int IvSize = 16;
        private const int MacSize = 32;

        private static byte[] DeriveKey(string purpose)
        {
            using var sha = SHA256.Create();

            var input = Encoding.UTF8.GetBytes(
                SecretPhrase + "|" + purpose
            );

            return sha.ComputeHash(input);
        }

        public static string Encrypt(string decrypted)
        {
            var plainBytes = Encoding.UTF8.GetBytes(decrypted);

            using var aes = Aes.Create();

            aes.KeySize = 256;
            aes.BlockSize = 128;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;

            aes.Key = DeriveKey("ENCRYPTION");
            aes.GenerateIV();

            byte[] cipherBytes;

            using (var encryptor = aes.CreateEncryptor())
            {
                cipherBytes = encryptor.TransformFinalBlock(
                    plainBytes,
                    0,
                    plainBytes.Length
                );
            }

            // Dados autenticados: IV + texto criptografado.
            var authenticatedData =
                new byte[aes.IV.Length + cipherBytes.Length];

            Buffer.BlockCopy(
                aes.IV, 0,
                authenticatedData, 0,
                aes.IV.Length
            );

            Buffer.BlockCopy(
                cipherBytes, 0,
                authenticatedData, aes.IV.Length,
                cipherBytes.Length
            );

            byte[] mac;

            using (var hmac =
                   new HMACSHA256(DeriveKey("AUTHENTICATION")))
            {
                mac = hmac.ComputeHash(authenticatedData);
            }

            // Formato final: HMAC + IV + CipherText.
            var result = new byte[mac.Length + authenticatedData.Length];

            Buffer.BlockCopy(mac, 0, result, 0, mac.Length);

            Buffer.BlockCopy(
                authenticatedData, 0,
                result, mac.Length,
                authenticatedData.Length
            );

            return Convert.ToBase64String(result);
        }

        public static string Decrypt(string encrypted)
        {
            var data = Convert.FromBase64String(encrypted);

            if (data.Length < MacSize + IvSize + 16)
            {
                throw new CryptographicException("O conteúdo criptografado está incompleto.");
            }

            var receivedMac = new byte[MacSize];

            Buffer.BlockCopy(
                data, 0,
                receivedMac, 0,
                MacSize
            );

            var authenticatedData =
                new byte[data.Length - MacSize];

            Buffer.BlockCopy(
                data, MacSize,
                authenticatedData, 0,
                authenticatedData.Length
            );

            byte[] expectedMac;

            using (var hmac =
                   new HMACSHA256(DeriveKey("AUTHENTICATION")))
            {
                expectedMac = hmac.ComputeHash(authenticatedData);
            }

            if (!FixedTimeEquals(receivedMac, expectedMac))
            {
                throw new CryptographicException(
                    "A autenticação do arquivo de save falhou."
                );
            }

            var iv = new byte[IvSize];

            Buffer.BlockCopy(
                authenticatedData, 0,
                iv, 0,
                IvSize
            );

            var cipherLength = authenticatedData.Length - IvSize;

            var cipherBytes = new byte[cipherLength];

            Buffer.BlockCopy(
                authenticatedData, IvSize,
                cipherBytes, 0,
                cipherLength
            );

            using var aes = Aes.Create();

            aes.KeySize = 256;
            aes.BlockSize = 128;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;

            aes.Key = DeriveKey("ENCRYPTION");
            aes.IV = iv;

            byte[] plainBytes;

            using (var decryptor = aes.CreateDecryptor())
            {
                plainBytes = decryptor.TransformFinalBlock(
                    cipherBytes,
                    0,
                    cipherBytes.Length
                );
            }

            return Encoding.UTF8.GetString(plainBytes);
        }

        private static bool FixedTimeEquals(byte[] left, byte[] right)
        {
            if (left == null || right == null ||
                left.Length != right.Length)
            {
                return false;
            }

            var difference = 0;

            for (var i = 0; i < left.Length; i++)
                difference |= left[i] ^ right[i];

            return difference == 0;
        }
    }
}
