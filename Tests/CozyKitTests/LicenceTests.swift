import XCTest
@testable import CozyKit

final class LicenceTests: XCTestCase {
    private func record(lastValidated: Date) -> LicenceRecord {
        LicenceRecord(key: "2b1f8e2d-c41e-4e8f-b2d3-d9fd61c38f43", instanceID: "lki_1", productID: "pdt_x",
                      plan: .personal, customerEmail: nil, activatedAt: lastValidated, lastValidated: lastValidated)
    }

    func testPlansCoverTwoAndSixMacs() {
        XCTAssertEqual(LicencePlan.personal.macs, 2)
        XCTAssertEqual(LicencePlan.family.macs, 6)
    }

    func testOnlySkyDriftProductsAreAccepted() {
        XCTAssertEqual(LicenceMode.test.plan(forProduct: "pdt_0Nu0Z7eOD01UIhPcVsqR8"), .personal)
        XCTAssertEqual(LicenceMode.test.plan(forProduct: "pdt_0Nu0Z7iEDpKAxc4sCWdti"), .family)
        // Another app sold by the same business.
        XCTAssertNil(LicenceMode.test.plan(forProduct: "pdt_0NtCK90moBxIR8oEDOmZh"))
        XCTAssertEqual(LicenceMode.live.plan(forProduct: "pdt_0Nu3uEIG4IaBDBlscnsF0"), .personal)
        XCTAssertEqual(LicenceMode.live.plan(forProduct: "pdt_0Nu3uEEN53MWUJ5Qkht3J"), .family)
        // Test keys never work in a live build, nor live keys in a test build.
        XCTAssertNil(LicenceMode.live.plan(forProduct: "pdt_0Nu0Z7eOD01UIhPcVsqR8"))
        XCTAssertNil(LicenceMode.test.plan(forProduct: "pdt_0Nu3uEIG4IaBDBlscnsF0"))
        XCTAssertEqual(LicenceMode.test.server.host, "test.dodopayments.com")
        XCTAssertEqual(LicenceMode.live.server.host, "live.dodopayments.com")
    }

    func testPastedKeysAreTidied() {
        XCTAssertEqual(LicencePolicy.normalise("  \"2b1f8e2d-c41e-4e8f-b2d3-d9fd61c38f43\"\n"),
                       "2b1f8e2d-c41e-4e8f-b2d3-d9fd61c38f43")
        XCTAssertTrue(LicencePolicy.looksLikeKey(" 2b1f8e2d-c41e-4e8f-b2d3-d9fd61c38f43 "))
        XCTAssertTrue(LicencePolicy.looksLikeKey("2B1F8E2D-C41E-4E8F-B2D3-D9FD61C38F43"))
        XCTAssertFalse(LicencePolicy.looksLikeKey("2b1f8e2d-c41e-4e8f-b2d3"))
        XCTAssertFalse(LicencePolicy.looksLikeKey("hello"))
        XCTAssertFalse(LicencePolicy.looksLikeKey("2b1f8e2d-c41e-4e8f-b2d3-d9fd61c38f4!"))
    }

    func testWeeklyCheck() {
        let now = Date()
        XCTAssertFalse(LicencePolicy.needsCheck(record(lastValidated: now.addingTimeInterval(-86400)), now: now))
        XCTAssertTrue(LicencePolicy.needsCheck(record(lastValidated: now.addingTimeInterval(-8 * 86400)), now: now))
        // A last check far in the future (an edited date) is checked at once.
        XCTAssertTrue(LicencePolicy.needsCheck(record(lastValidated: now.addingTimeInterval(5 * 86400)), now: now))
    }

    func testThirtyDaysOffline() {
        let now = Date()
        XCTAssertTrue(LicencePolicy.isUsable(record(lastValidated: now.addingTimeInterval(-29 * 86400)), now: now))
        XCTAssertFalse(LicencePolicy.isUsable(record(lastValidated: now.addingTimeInterval(-31 * 86400)), now: now))
        XCTAssertFalse(LicencePolicy.isUsable(record(lastValidated: now.addingTimeInterval(5 * 86400)), now: now))
        XCTAssertEqual(LicencePolicy.daysLeft(record(lastValidated: now.addingTimeInterval(-20 * 86400 - 60)), now: now), 9)
    }

    func testShortKey() {
        XCTAssertEqual(record(lastValidated: Date()).shortKey, "…8F43")
    }

    func testDecodesDodoAnswers() throws {
        let json = """
        {"id":"lki_123","business_id":"bus_1","created_at":"2026-12-14T10:00:00Z","license_key_id":"lic_1",
         "name":"Studio Mac","product":{"product_id":"pdt_0Nu0Z7eOD01UIhPcVsqR8","name":"SkyDrift · 2 Macs"},
         "customer":{"customer_id":"cus_1","email":"a@b.c","name":"A"}}
        """
        let activation = try JSONDecoder().decode(DodoLicenceAPI.Activation.self, from: Data(json.utf8))
        XCTAssertEqual(activation.id, "lki_123")
        XCTAssertEqual(activation.product?.product_id, "pdt_0Nu0Z7eOD01UIhPcVsqR8")
        XCTAssertEqual(activation.customer?.email, "a@b.c")
        let failure = try JSONDecoder().decode(DodoLicenceAPI.Failure.self,
                                               from: Data(#"{"code":"LICENSE_KEY_LIMIT_REACHED","message":"x"}"#.utf8))
        XCTAssertTrue(DodoLicenceAPI.message(status: 422, failure: failure).contains("all the Macs"))
        XCTAssertTrue(try JSONDecoder().decode(DodoLicenceAPI.Validation.self, from: Data(#"{"valid":true}"#.utf8)).valid)
    }
}
