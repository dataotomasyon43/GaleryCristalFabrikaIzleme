namespace FactoryMonitor.Core.Enums;

public enum Severity { Info, Warning, Critical }

public enum AlarmCondition { GreaterThan, LessThan, Equal, NotEqual }

public enum MachineEventType { Started, Stopped, DataLost }

public enum CommunicationEventType { Connected, Disconnected, ReadError }

public enum LayoutStatus { Draft, Published, Archived }

public enum BackupOutcome { Running, Succeeded, Failed }
