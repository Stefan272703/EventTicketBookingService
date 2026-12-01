using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Formatting.Compact;

namespace BuildingBlocks.Observabality
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddCustomOpenTelemetry(this IServiceCollection services, IConfiguration configuration, string serviceName)
        {
            services.AddOpenTelemetry()
                .WithTracing(tracing =>
                {
                    tracing
                    // Задаем имя сервиса в системе для определенного микросервиса
                    .ConfigureResource(r => r.AddService(serviceName: serviceName))

                    // Автоматически собираем все входящие HTTP-запросы к API
                    // Настраиваем автосбор входящих запросов с фильтрацией
                    .AddAspNetCoreInstrumentation(options =>
                    {
                        // Исключаем системные запросы из трейсинга
                        options.Filter = httpcontext =>
                        {
                            var path = httpcontext.Request.Path;

                            // Если запрос идет на /health или /metrics
                            return !path.StartsWithSegments("/health") &&
                                   !path.StartsWithSegments("/metrics");
                        };
                    })
                    // Автоматически отслеживаем все исходящие HTTP-вызовы через HtppClient
                    .AddHttpClientInstrumentation()
                    .AddEntityFrameworkCoreInstrumentation()
                    // Настраиваем экспорт по протоколу OTLP
                    .AddOtlpExporter(options =>
                    { 
                        // Указываем адрес, где запущен Jaeger в настройках appsettings.json микросервиса
                        options.Endpoint = new Uri(configuration["Otlp:Endpoint"]!);

                        // Выбираем протокол (http)
                        options.Protocol = OpenTelemetry.Exporter.OtlpExportProtocol.HttpProtobuf;

                        // Настройка пакетного процессора
                        // Отправка каждые 2 секунды
                        options.BatchExportProcessorOptions.ScheduledDelayMilliseconds = 2000;

                        // Тайм-аут ответа 3 секунды
                        options.BatchExportProcessorOptions.ExporterTimeoutMilliseconds = 3000;
                    });
                })
                .WithMetrics(metrics =>
                    metrics
                    .ConfigureResource(r => r.AddService(serviceName: serviceName))
                    .AddAspNetCoreInstrumentation()
                    .AddRuntimeInstrumentation()
                    .AddPrometheusExporter()
                );

            return services;
        }

        public static IHostBuilder AddCustomSerilog(this IHostBuilder host)
        {
            host.UseSerilog((ctx, cfg) =>
            {
                cfg.ReadFrom.Configuration(ctx.Configuration)
                    .WriteTo.Console(new CompactJsonFormatter());
            });

            return host;
        }
    }
}
