// Twin of Tests/CozyKitTests/LicenceTests.swift
using System.Text.Json;

namespace CozyKit.Tests;

public class LicenceTests
{
    private LicenceRecord record(DateTime lastValidated) =>
        new LicenceRecord(key: "2b1f8e2d-c41e-4e8f-b2d3-d9fd61c38f43", instanceID: "lki_1", productID: "pdt_x",
                          plan: LicencePlan.personal, customerEmail: null, activatedAt: lastValidated, lastValidated: lastValidated);

    [Fact]
    public void testPlansCoverTwoAndSixMacs()
    {
        XCTAssertEqual(LicencePlan.personal.macs, 2);
        XCTAssertEqual(LicencePlan.family.macs, 6);
    }

    [Fact]
    public void testOnlySkyDriftProductsAreAccepted()
    {
        XCTAssertEqual(LicenceMode.test.plan(forProduct: "pdt_0Nu0Z7eOD01UIhPcVsqR8"), LicencePlan.personal);
        XCTAssertEqual(LicenceMode.test.plan(forProduct: "pdt_0Nu0Z7iEDpKAxc4sCWdti"), LicencePlan.family);
        // Another app sold by the same business.
        XCTAssertNil(LicenceMode.test.plan(forProduct: "pdt_0NtCK90moBxIR8oEDOmZh"));
        XCTAssertEqual(LicenceMode.live.plan(forProduct: "pdt_0Nu3uEIG4IaBDBlscnsF0"), LicencePlan.personal);
        XCTAssertEqual(LicenceMode.live.plan(forProduct: "pdt_0Nu3uEEN53MWUJ5Qkht3J"), LicencePlan.family);
        // Test keys never work in a live build, nor live keys in a test build.
        XCTAssertNil(LicenceMode.live.plan(forProduct: "pdt_0Nu0Z7eOD01UIhPcVsqR8"));
        XCTAssertNil(LicenceMode.test.plan(forProduct: "pdt_0Nu3uEIG4IaBDBlscnsF0"));
        XCTAssertEqual(LicenceMode.test.server.Host, "test.dodopayments.com");
        XCTAssertEqual(LicenceMode.live.server.Host, "live.dodopayments.com");
    }

    [Fact]
    public void testPastedKeysAreTidied()
    {
        XCTAssertEqual(LicencePolicy.normalise("  \"2b1f8e2d-c41e-4e8f-b2d3-d9fd61c38f43\"\n"),
                       "2b1f8e2d-c41e-4e8f-b2d3-d9fd61c38f43");
        XCTAssertTrue(LicencePolicy.looksLikeKey(" 2b1f8e2d-c41e-4e8f-b2d3-d9fd61c38f43 "));
        XCTAssertTrue(LicencePolicy.looksLikeKey("2B1F8E2D-C41E-4E8F-B2D3-D9FD61C38F43"));
        XCTAssertFalse(LicencePolicy.looksLikeKey("2b1f8e2d-c41e-4e8f-b2d3"));
        XCTAssertFalse(LicencePolicy.looksLikeKey("hello"));
        XCTAssertFalse(LicencePolicy.looksLikeKey("2b1f8e2d-c41e-4e8f-b2d3-d9fd61c38f4!"));
    }

    [Fact]
    public void testWeeklyCheck()
    {
        var now = DateTime.UtcNow;
        XCTAssertFalse(LicencePolicy.needsCheck(record(lastValidated: now.AddSeconds(-86400)), now: now));
        XCTAssertTrue(LicencePolicy.needsCheck(record(lastValidated: now.AddSeconds(-8 * 86400)), now: now));
        // A last check far in the future (an edited date) is checked at once.
        XCTAssertTrue(LicencePolicy.needsCheck(record(lastValidated: now.AddSeconds(5 * 86400)), now: now));
    }

    [Fact]
    public void testThirtyDaysOffline()
    {
        var now = DateTime.UtcNow;
        XCTAssertTrue(LicencePolicy.isUsable(record(lastValidated: now.AddSeconds(-29 * 86400)), now: now));
        XCTAssertFalse(LicencePolicy.isUsable(record(lastValidated: now.AddSeconds(-31 * 86400)), now: now));
        XCTAssertFalse(LicencePolicy.isUsable(record(lastValidated: now.AddSeconds(5 * 86400)), now: now));
        XCTAssertEqual(LicencePolicy.daysLeft(record(lastValidated: now.AddSeconds(-20 * 86400 - 60)), now: now), 9);
    }

    [Fact]
    public void testShortKey()
    {
        XCTAssertEqual(record(lastValidated: DateTime.UtcNow).shortKey, "…8F43");
    }

    [Fact]
    public void testDecodesDodoAnswers()
    {
        var json = """
        {"id":"lki_123","business_id":"bus_1","created_at":"2026-12-14T10:00:00Z","license_key_id":"lic_1",
         "name":"Studio Mac","product":{"product_id":"pdt_0Nu0Z7eOD01UIhPcVsqR8","name":"SkyDrift · 2 Macs"},
         "customer":{"customer_id":"cus_1","email":"a@b.c","name":"A"}}
        """;
        var activation = JsonSerializer.Deserialize<DodoLicenceAPI.Activation>(json)!;
        XCTAssertEqual(activation.id, "lki_123");
        XCTAssertEqual(activation.product?.product_id, "pdt_0Nu0Z7eOD01UIhPcVsqR8");
        XCTAssertEqual(activation.customer?.email, "a@b.c");
        var failure = JsonSerializer.Deserialize<DodoLicenceAPI.Failure>("""{"code":"LICENSE_KEY_LIMIT_REACHED","message":"x"}""");
        XCTAssertTrue(DodoLicenceAPI.message(status: 422, failure: failure).Contains("all the Macs"));
        XCTAssertTrue(JsonSerializer.Deserialize<DodoLicenceAPI.Validation>("""{"valid":true}""")!.valid);
    }
}
