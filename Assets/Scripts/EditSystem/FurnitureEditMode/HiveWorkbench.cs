using System.Collections.Generic;
using EditSystem.WorkbenchEditMode;

namespace EditSystem.FurnitureEditMode
{
    public class HiveWorkbench
    {
        private readonly WorkbenchDefinitionScrObj _workbenchDefinition;
        
        private readonly Queue<string> _workersQueue = new();
        private readonly List<string> _currentWorkers = new();

        public Stat ProductionPerSecond;

        public HiveWorkbench(WorkbenchDefinitionScrObj workbenchDefinition)
        {
            _workbenchDefinition = workbenchDefinition;
            
            ProductionPerSecond = new Stat(workbenchDefinition.productionPerSecond);
        }
        
        public float EvaluateProductionPerSecond()
        {
            bool hasWorkers = _currentWorkers.Count == _workbenchDefinition.requiredWorkerAmount;
            
            // Production is on only with enough workers
            while (!hasWorkers)
            {
                if (_workersQueue.TryDequeue(out var newWorker))
                {
                    _currentWorkers.Add(newWorker);
                    hasWorkers = _currentWorkers.Count == _workbenchDefinition.requiredWorkerAmount;
                }
                else
                {
                    return 0f;
                }
            }
            
            ProductionPerSecond.UpdateValue();

            return ProductionPerSecond.FinalValue;
        }
        
        public void AssignWorkerToQueue(string worker)
        {
            _workersQueue.Enqueue(worker);
        }
    }
}