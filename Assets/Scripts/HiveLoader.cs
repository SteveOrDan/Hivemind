using System.Collections;
using UI.LoadingScreen;
using UnityEngine;

public class HiveLoader : MonoBehaviour, ISceneInitializer
{
    public float InitProgress { get; private set; }
    public bool IsInitialized { get; private set; }

    private void Awake()
    {
        SceneLoader.Instance.RegisterInitializer(this);
    }

    public void Initialize()
    {
        StartCoroutine(InitializeHive());
    }
    
    private IEnumerator InitializeHive()
    {
        InitProgress = 0f;
        IsInitialized = false;
        
        var currentHive = GameManager.Instance.currentHive;
        
        int total = currentHive.cellPositions.Count;

        for (int i = 0; i < total; i++)
        {
            BuildCell(currentHive.cellPositions[i]);

            InitProgress = (float)(i + 1) / total;

            // Yield every 10 cells to avoid freezing for one frame
            // TODO: Test with different numbers to check CPU load
            if (i % 10 == 0)
                yield return null;
        }

        IsInitialized = true;
    }
    
    private void BuildCell(Vector2Int position)
    {
        // Placeholder for actual cell building logic
        // TODO: Implement it
        Debug.Log("Building cell at: " + position);
    }
}