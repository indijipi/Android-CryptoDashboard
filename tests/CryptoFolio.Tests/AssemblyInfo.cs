// Les tests de sauvegarde vident le réservoir global de connexions SQLite (ClearAllPools) :
// ils ne doivent pas tourner en parallèle avec d'autres tests qui utilisent une base.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
