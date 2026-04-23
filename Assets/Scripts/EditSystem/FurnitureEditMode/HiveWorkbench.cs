using System.Collections.Generic;
using EditSystem.WorkbenchEditMode;

namespace EditSystem.FurnitureEditMode
{
    public class HiveWorkbench
    {
        private WorkbenchDefinitionScrObj _workbenchDefinition;
        
        private readonly Queue<string> _workersQueue = new();
        private readonly List<string> _currentWorkers = new();
        
        private float _productionPerSecondPercentageBuff;
        
        private float _currentProductionPerSecond;

        public void EvaluateProductionPerSecond()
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
                    _currentProductionPerSecond = 0f;
                    return;
                }
            }
            
            _currentProductionPerSecond = _workbenchDefinition.resourcePerSecond * (1 + _productionPerSecondPercentageBuff);
        }
        
        public void AssignWorkerToQueue(string worker)
        {
            _workersQueue.Enqueue(worker);
            
            EvaluateProductionPerSecond();
        }
    }
}