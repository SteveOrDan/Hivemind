using UnityEngine;

public class DeBug : MonoBehaviour
{
    [SerializeField] private Bee beePrefab;

    private void Start()
    {
        Bee bee1 = Instantiate(beePrefab, Vector3.zero, Quaternion.identity);
        bee1.Initialize(BeeSpecies.HoneyBee, BeeSpecies.KillerBee, BeeSpecies.JapaneseBee);
        //Bee bee2 = Instantiate(beePrefab, BeeSpecies.Leafcutter, BeeSpecies.VultureBee);
        //Bee bee3 = Instantiate(beePrefab, BeeSpecies.CuckooBee, BeeSpecies.KillerBee);

    }

}
