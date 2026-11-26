using CoreBridge.Domain.Entities;
using CoreBridge.Domain.Enums;
using CoreBridge.Infrastructure.Intake;
using Microsoft.EntityFrameworkCore;

namespace CoreBridge.Tests;

public sealed class IntakeImportTests(CoreBridgeFactory factory) : IClassFixture<CoreBridgeFactory>
{
    private static readonly Guid TenantId = Guid.Parse("00000000-0000-0000-0000-000000000099");

    [Fact]
    public async Task ImportUpsertsAllTablesAndWritesFaqKnowledge()
    {
        await SeedTenantAsync();
        var dir = CreateIntakeDir();

        var report = await RunImportAsync(dir);
        Assert.True(report.Success);
        Assert.Equal(2, report.EventTypesUpserted);
        Assert.Equal(2, report.ZonesUpserted);
        Assert.Equal(2, report.MusiciansUpserted);
        Assert.Equal(1, report.FaqEntriesWritten);
        Assert.Equal(1, report.FaqMissingAnswers);

        await factory.UseDbAsync(async db =>
        {
            Assert.Equal(2, await db.EventTypes.CountAsync(x => x.TenantId == TenantId && x.IsActive));
            Assert.Equal(35000m, (await db.EventTypes.SingleAsync(x => x.Code == "evento_privado")).BasePriceMxn);
            Assert.Equal(10m, (await db.ZoneSurcharges.SingleAsync(x => x.Code == "puebla_estado")).Percent);
            Assert.True((await db.Musicians.SingleAsync(x => x.Name == "Brenda Torres")).IsAuthorizedContact);
        });

        var faqPath = Path.Combine(dir, "salida", "agente_faq.md");
        Assert.True(File.Exists(faqPath));
        var faq = File.ReadAllText(faqPath);
        Assert.Contains("¿Cuánto cuesta?", faq);
        Assert.DoesNotContain("¿Pregunta sin respuesta?", faq);
    }

    [Fact]
    public async Task ReimportUpdatesWithoutDuplicatesAndDeactivatesMissingRows()
    {
        await SeedTenantAsync();
        var dir = CreateIntakeDir();
        await RunImportAsync(dir);

        File.WriteAllText(Path.Combine(dir, "01_catalogo_servicios.csv"),
            "codigo,nombre,descripcion,que_incluye,tarifa_base_mxn,duracion_minutos,activo\n" +
            "evento_privado,Evento privado,Desc,Incluye,38000,90,si\n");
        var report = await RunImportAsync(dir);

        Assert.True(report.Success);
        Assert.Equal(1, report.EventTypesUpserted);
        Assert.Equal(1, report.EventTypesDeactivated);

        await factory.UseDbAsync(async db =>
        {
            Assert.Equal(2, await db.EventTypes.IgnoreQueryFilters().CountAsync(x => x.TenantId == TenantId));
            Assert.Equal(38000m, (await db.EventTypes.IgnoreQueryFilters().SingleAsync(x => x.Code == "evento_privado")).BasePriceMxn);
            Assert.False((await db.EventTypes.IgnoreQueryFilters().SingleAsync(x => x.Code == "baile_sonidero")).IsActive);
        });
    }

    [Fact]
    public async Task RowErrorsAreReportedInSpanishAndSkipped()
    {
        await SeedTenantAsync();
        var dir = CreateIntakeDir();
        File.WriteAllText(Path.Combine(dir, "01_catalogo_servicios.csv"),
            "codigo,nombre,descripcion,que_incluye,tarifa_base_mxn,duracion_minutos,activo\n" +
            "evento_privado,Evento privado,Desc,Incluye,no-es-numero,90,si\n" +
            "baile_sonidero,Baile sonidero,Desc,Incluye,45000,120,si\n");

        var report = await RunImportAsync(dir);
        Assert.False(report.Success);
        var error = Assert.Single(report.Errors);
        Assert.Equal("tarifa_base_mxn", error.Column);
        Assert.Equal(2, error.Row);
        Assert.Equal(1, report.EventTypesUpserted);

        await factory.UseDbAsync(async db =>
        {
            Assert.Single(await db.EventTypes.Where(x => x.TenantId == TenantId).ToListAsync());
        });
    }

    private async Task SeedTenantAsync()
    {
        await factory.ResetDatabaseAsync();
        await factory.UseDbAsync(async db =>
        {
            db.Tenants.Add(new Tenant { Id = TenantId, Name = "Tenant Intake Test", Status = TenantStatus.Active, MonthlyQuotaAmount = 0m });
            await db.SaveChangesAsync();
        });
    }

    private async Task<IntakeImportReport> RunImportAsync(string dir)
    {
        IntakeImportReport? result = null;
        await factory.UseDbAsync(async db =>
        {
            result = await new IntakeImportService(db, TimeProvider.System).ImportAsync(TenantId, dir);
        });
        return result!;
    }

    private static string CreateIntakeDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "intake-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "01_catalogo_servicios.csv"),
            "codigo,nombre,descripcion,que_incluye,tarifa_base_mxn,duracion_minutos,activo\n" +
            "evento_privado,Evento privado,Show completo,Show + técnica,35000,90,si\n" +
            "baile_sonidero,Baile sonidero,Set sonidero,Set de 2 horas,45000,120,si\n");
        File.WriteAllText(Path.Combine(dir, "02_zonas_recargos.csv"),
            "codigo,nombre,recargo_porcentaje,activo\n" +
            "puebla_local,Puebla capital,0,si\n" +
            "puebla_estado,Interior del estado,10,si\n");
        File.WriteAllText(Path.Combine(dir, "03_musicos.csv"),
            "nombre,rol_o_instrumento,telefono,es_contacto_autorizado,orden_visualizacion,activo\n" +
            "Contacto Directo General,Comitiva autorizada,+52 222 000 0000,si,1,si\n" +
            "Brenda Torres,Comitiva autorizada,+52 222 000 0001,si,2,si\n");
        File.WriteAllText(Path.Combine(dir, "04_politicas_faq.csv"),
            "categoria,pregunta,respuesta_oficial,activo\n" +
            "cotizacion,¿Cuánto cuesta?,Depende del tipo de evento y la zona.,si\n" +
            "cotizacion,¿Pregunta sin respuesta?,,si\n");
        return dir;
    }
}
