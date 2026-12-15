using AppAjuntament.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;

namespace AppAjuntament.Tests.Infraestructura;

/// <summary>Un <see cref="DatabaseLoggerService"/> que escriu a la BD de proves, per als serveis que el necessiten.</summary>
public static class RegistreFals
{
    private sealed class EntornFals : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "prova";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = "";
        public string EnvironmentName { get; set; } = "Development";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    public static DatabaseLoggerService Crea(BdProves bd) =>
        new(bd.NovaFactoria(), new HttpContextAccessor(), new EntornFals(), new ConfigurationBuilder().Build());
}
