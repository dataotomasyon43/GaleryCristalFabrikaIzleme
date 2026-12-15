namespace FactoryMonitor.Core.Models;

/// <summary>Programın bilgisayara nasıl yerleştiği. Veri klasörünü ve toplayıcının nasıl çalıştığını belirler.</summary>
public enum InstallMode
{
    /// <summary>Geliştirme ortamı; toplayıcı elle başlatılır.</summary>
    Development,
    /// <summary>Yönetici kurulumu: toplayıcı Windows servisidir, oturum açılmadan da çalışır.</summary>
    Service,
    /// <summary>Yetkisiz kurulum: toplayıcı kullanıcı oturum açınca başlar.</summary>
    User,
    /// <summary>Zip'ten çalışır; veriler program klasöründedir.</summary>
    Portable,
}
