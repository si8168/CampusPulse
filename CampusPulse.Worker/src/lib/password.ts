import { base64ToBytes, bytesToBase64, utf8 } from "./encoding";

const algorithm = "pbkdf2-sha256";
// Cloudflare Workers Web Crypto rejects PBKDF2 iteration counts above 100,000.
const iterations = 100_000;
const maxSupportedIterations = 100_000;
const saltSize = 16;
const hashSize = 32;

async function derivePassword(
  password: string,
  salt: Uint8Array,
  iterationCount: number,
  length: number,
): Promise<Uint8Array> {
  const key = await crypto.subtle.importKey(
    "raw",
    utf8(password),
    "PBKDF2",
    false,
    ["deriveBits"],
  );
  const derived = await crypto.subtle.deriveBits(
    {
      name: "PBKDF2",
      hash: "SHA-256",
      salt,
      iterations: iterationCount,
    },
    key,
    length * 8,
  );
  return new Uint8Array(derived);
}

function constantTimeEqual(left: Uint8Array, right: Uint8Array): boolean {
  if (left.length !== right.length) return false;
  let difference = 0;
  for (let index = 0; index < left.length; index += 1) {
    difference |= left[index]! ^ right[index]!;
  }
  return difference === 0;
}

export async function hashPassword(password: string): Promise<string> {
  const salt = crypto.getRandomValues(new Uint8Array(saltSize));
  const hash = await derivePassword(password, salt, iterations, hashSize);
  return `$${algorithm}$${iterations}$${bytesToBase64(salt)}$${bytesToBase64(hash)}`;
}

export async function verifyPassword(
  password: string,
  storedHash: string,
): Promise<{ valid: boolean; needsRehash: boolean }> {
  if (!password || !storedHash) return { valid: false, needsRehash: false };

  if (!storedHash.startsWith("$")) {
    try {
      const expected = base64ToBytes(storedHash);
      const actual = new Uint8Array(await crypto.subtle.digest("SHA-256", utf8(password)));
      return {
        valid: expected.length === hashSize && constantTimeEqual(actual, expected),
        needsRehash: true,
      };
    } catch {
      return { valid: false, needsRehash: false };
    }
  }

  const parts = storedHash.split("$");
  if (parts.length !== 5 || parts[1] !== algorithm) {
    return { valid: false, needsRehash: false };
  }

  const storedIterations = Number.parseInt(parts[2] ?? "", 10);
  if (
    !Number.isInteger(storedIterations)
    || storedIterations < 10_000
    || storedIterations > maxSupportedIterations
  ) {
    return { valid: false, needsRehash: false };
  }

  try {
    const salt = base64ToBytes(parts[3]!);
    const expected = base64ToBytes(parts[4]!);
    if (salt.length < saltSize || expected.length !== hashSize) {
      return { valid: false, needsRehash: false };
    }
    const actual = await derivePassword(password, salt, storedIterations, expected.length);
    return {
      valid: constantTimeEqual(actual, expected),
      needsRehash: storedIterations < iterations,
    };
  } catch {
    return { valid: false, needsRehash: false };
  }
}
