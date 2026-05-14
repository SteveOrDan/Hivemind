using UnityEngine;

namespace Bee
{
    public class DeBug : MonoBehaviour
    {
        [SerializeField] private Bee beePrefab;

        private void Start()
        {
            var bee1 = Instantiate(beePrefab, Vector3.zero, Quaternion.identity);
            var bee2 = Instantiate(beePrefab, Vector3.zero, Quaternion.identity);
            var bee3 = Instantiate(beePrefab, Vector3.zero, Quaternion.identity);
            var bee4 = Instantiate(beePrefab, Vector3.zero, Quaternion.identity);
            bee1.Initialize(BeeSpecies.KillerBee, BeeSpecies.KillerBee, BeeSpecies.KillerBee);
            bee2.Initialize(BeeSpecies.DiggerBee, BeeSpecies.DiggerBee, BeeSpecies.DiggerBee);
            bee3.Initialize(BeeSpecies.CuckooBee, BeeSpecies.CuckooBee, BeeSpecies.CuckooBee);
            bee4.Initialize(BeeSpecies.BumbleBee, BeeSpecies.BumbleBee, BeeSpecies.BumbleBee);
        }
    }
}