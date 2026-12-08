using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Scadex.Business.Utils.Realtime.EventObservers;
using Scadex.CameraManagement;
using Scadex.DataAccess.Interceptors;
using Scadex.Signalization.BackgroundServices;
using Scadex.Signalization.DataAccess;
using Scadex.Signalization.Engine;
using Scadex.Signalization.Hubs;
using Scadex.Signalization.Hubs.Notifiers;
using Scadex.Signalization.Queue;
using Scadex.Signalization.Runtime;
using Scadex.Signalization.Services.Abstract;
using Scadex.Signalization.Services.Concrete;
using Scadex.Signalization.Utils.Realtime;
using static Scadex.Model.Enums.EntityEnums;

namespace Scadex.Signalization;

public static class SignalizationModule
{
    public const string AppSettingsEnabledKey = "Modules:Signalization:Enabled";

    public static bool IsEnabled(IConfiguration configuration) => configuration.GetValue<bool>(AppSettingsEnabledKey);

    /// <summary>
    /// Açık işlemi elle kapatma izni (<c>Permission.SignalSessionClose</c>) — policy adı izin koduyla aynıdır ve policy çekirdekte
    /// <c>AddPermissionPolicies</c> ile her izin için kaydedilir; modül ayrıca tanımlamaz.
    /// </summary>
    public const string SessionClosePolicy = nameof(Permission.SignalSessionClose);
}

public static class ServiceRegistration
{
    public static IMvcBuilder AddSignalizationModule(this IMvcBuilder mvc, IConfiguration configuration)
    {
        if (SignalizationModule.IsEnabled(configuration))
        {
            // Çözüm → modül bağımlılığı: giriş kareleri CameraManagement'tan çekilir. Kapalıyken açmak hatalı kurulumdur; hata ilk kare
            // işinde DI hatası olarak değil, açılışta anlaşılır bir mesajla çıksın.
            if (!CameraManagementModule.IsEnabled(configuration))
                throw new InvalidOperationException(
                    $"Sinyalizasyon çözümü CameraManagement modülüne bağımlıdır: '{SignalizationModule.AppSettingsEnabledKey}' açıkken '{CameraManagementModule.AppSettingsEnabledKey}' de true olmalı.");

            mvc.Services.AddSignalizationServices(configuration);
        }
        else
        {
            var moduleAssembly = typeof(ServiceRegistration).Assembly;

            // IsEnabled false olsa bile "moduleAssembly" WebAPI'nin referansı old için controller'lar otomatik keşfedilir ve route eşleşmesi
            // halinde ilgili action metoda arkaplanda istek düşer di ve openapi/swagger enpointleri varmış gibi sunar dı.
            // Servisler eklenmediği için her istekte DI hatasiyla 500 donerdi. Aşağıda çıkartılınca 404 doner ve OpenAPI'de görunmezler.
            mvc.ConfigureApplicationPartManager(manager =>
            {
                var parts = manager.ApplicationParts.OfType<AssemblyPart>().Where(p => p.Assembly == moduleAssembly).ToList();

                foreach (var part in parts)
                    manager.ApplicationParts.Remove(part);
            });
        }

        return mvc;
    }

    /// <summary>
    /// Modulun hub'ini esler: <c>/hubs/signalization</c>. Hub'lar controller'lar gibi otomatik kesfedilmez; modul kapaliysa hic
    /// eslenmez ve negotiate 404 doner (servisleri de kayitli olmadigi icin eslenseydi her baglantida DI hatasi olurdu).
    /// </summary>
    public static IEndpointRouteBuilder MapSignalizationHubs(this IEndpointRouteBuilder app, IConfiguration configuration)
    {
        if (SignalizationModule.IsEnabled(configuration))
            app.MapHub<SignalizationHub>("/hubs/signalization");

        return app;
    }

    private static IServiceCollection AddSignalizationServices(this IServiceCollection services, IConfiguration configuration)
    {
        #region DB CONTEXT
        string connectionString = configuration.GetConnectionString("Database") ?? 
            throw new InvalidOperationException("ConnectionStrings:Signalization ya da ConnectionStrings:Database tanimli degil.");

        // Oturum değişiklikleri kayıttan sonra signalization'a duyurur
        services.AddSingleton<ISignalizationNotifier, SignalizationNotifier>();
        services.AddSingleton<OperatorSessionChangeHandlerInterceptor>();

        services.AddDbContext<SignalizationDbContext>((serviceProvider, opt) =>
        {
            opt.UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", SignalizationDbContext.Schema))
               .AddInterceptors(serviceProvider.GetRequiredService<AuditInterceptor>())
               .AddInterceptors(serviceProvider.GetRequiredService<LifecycleInterceptor>())
               .AddInterceptors(serviceProvider.GetRequiredService<OperatorSessionChangeHandlerInterceptor>());
        });
        #endregion

        // Modulun DTO dogrulayicilari
        services.AddValidatorsFromAssembly(typeof(ServiceRegistration).Assembly);

        #region CALISMA ZAMANI
        // Kuyruklar SINGLETON olmak zorunda: dinleyici ve motor scoped'dir, kuyruk istekler arasi paylasilir.
        services.AddSingleton<SignalEventQueue>();
        services.AddSingleton<CameraCaptureQueue>();
        services.AddSingleton<SignalRealtimeQueue>();

        // Scadex Core Comunications
        services.AddScoped<IScadaEventObserver, SignalizationScadaObserver>();
        services.AddScoped<OperatorSessionEngine>();

        services.AddHostedService<SignalEventWorker>();
        services.AddHostedService<CameraCaptureWorker>();
        services.AddHostedService<SignalTimerWorker>();
        services.AddHostedService<SignalRealtimeWorker>();
        #endregion

        #region SERVISLER
        services.AddScoped<ISignalChannelStateService, SignalChannelStateService>();
        services.AddScoped<ISignalAuthorityService, SignalAuthorityService>();
        services.AddScoped<ISignalOperatorService, SignalOperatorService>();
        services.AddScoped<ISignalCabinetService, SignalCabinetService>();
        services.AddScoped<IOperatorSessionService, OperatorSessionService>();
        #endregion

        return services;
    }
}
