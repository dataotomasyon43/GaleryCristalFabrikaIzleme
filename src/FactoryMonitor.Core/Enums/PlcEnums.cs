namespace FactoryMonitor.Core.Enums;

/// <summary>Cihaz adresinin (D21000, M0 ...) Modbus adresine nasıl çevrileceğini belirler.</summary>
public enum PlcFamily { GenericModbus, DeltaAs, DeltaDvp }

public enum PlcProtocol { ModbusTcp }

/// <summary>Makine PLC'leri ile merkezi enerji PLC'si birbirinden bağımsız yönetilir.</summary>
public enum ConnectionRole { Machine, Energy }

public enum TagDataType { Bool, Int16, UInt16, Int32, UInt32, Int64, Float32, Float64 }

public enum WordOrder { LowWordFirst, HighWordFirst }

public enum ByteOrder { BigEndian, LittleEndian }

public enum PollingGroup { FastDigital, Analog, Energy, Gas, Slow }

/// <summary>Tag tanımının ne kadar güvenilir olduğu. Sahada doğrulanmayan tag arayüzde işaretlenir.</summary>
public enum TagVerification { Unverified, FromProjectFiles, VerifiedOnSite }
