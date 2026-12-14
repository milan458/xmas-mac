// Prints the public half (base64, for SUPublicEDKey) of a Sparkle EdDSA private key file, as exported by
// Sparkle's `generate_keys -x`. Used by .github/workflows/release.yml so only the private key is a secret.
//   swift scripts/sparkle_public_key.swift <private key file>
import CryptoKit
import Foundation

let path = CommandLine.arguments.dropFirst().first ?? ""
guard let text = try? String(contentsOfFile: path, encoding: .utf8),
      let key = Data(base64Encoded: text.trimmingCharacters(in: .whitespacesAndNewlines)) else {
    FileHandle.standardError.write(Data("Not a base64 Sparkle key: \(path)\n".utf8))
    exit(1)
}
switch key.count {
case 32: // The seed, Sparkle 2's export format.
    guard let privateKey = try? Curve25519.Signing.PrivateKey(rawRepresentation: key) else { exit(1) }
    print(privateKey.publicKey.rawRepresentation.base64EncodedString())
case 96: // The older format: the 64-byte expanded key, then the public key.
    print(key.suffix(32).base64EncodedString())
default:
    FileHandle.standardError.write(Data("Unexpected Sparkle key length: \(key.count) bytes\n".utf8))
    exit(1)
}
