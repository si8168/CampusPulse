import { base64UrlToBytes, bytesToBase64Url, decodeUtf8, utf8 } from "./encoding";
import type { AuthClaims, Bindings } from "../types";

const header = bytesToBase64Url(utf8(JSON.stringify({ alg: "HS256", typ: "JWT" })));

async function importKey(secret: string, usage: Array<"sign" | "verify">): Promise<CryptoKey> {
  if (utf8(secret).length < 32) {
    throw new Error("JWT_SECRET must contain at least 32 bytes.");
  }
  return crypto.subtle.importKey(
    "raw",
    utf8(secret),
    { name: "HMAC", hash: "SHA-256" },
    false,
    usage,
  );
}

export async function issueAccessToken(
  userId: number,
  role: "Student" | "Admin",
  env: Bindings,
): Promise<{ accessToken: string; expiresAt: string }> {
  const now = Math.floor(Date.now() / 1000);
  const configuredTtl = Number.parseInt(env.ACCESS_TOKEN_TTL_SECONDS, 10);
  const ttl = Number.isInteger(configuredTtl)
    ? Math.min(Math.max(configuredTtl, 300), 86_400)
    : 3_600;
  const claims: AuthClaims = {
    iss: env.JWT_ISSUER,
    aud: env.JWT_AUDIENCE,
    sub: String(userId),
    role,
    iat: now,
    exp: now + ttl,
  };
  const payload = bytesToBase64Url(utf8(JSON.stringify(claims)));
  const unsigned = `${header}.${payload}`;
  const key = await importKey(env.JWT_SECRET, ["sign"]);
  const signature = await crypto.subtle.sign("HMAC", key, utf8(unsigned));
  return {
    accessToken: `${unsigned}.${bytesToBase64Url(new Uint8Array(signature))}`,
    expiresAt: new Date(claims.exp * 1000).toISOString(),
  };
}

export async function verifyAccessToken(token: string, env: Bindings): Promise<AuthClaims> {
  const parts = token.split(".");
  if (parts.length !== 3) throw new Error("Malformed token.");

  const [encodedHeader, encodedPayload, encodedSignature] = parts as [string, string, string];
  const parsedHeader = JSON.parse(decodeUtf8(base64UrlToBytes(encodedHeader))) as {
    alg?: string;
    typ?: string;
  };
  if (parsedHeader.alg !== "HS256" || parsedHeader.typ !== "JWT") {
    throw new Error("Unsupported token.");
  }

  const key = await importKey(env.JWT_SECRET, ["verify"]);
  const validSignature = await crypto.subtle.verify(
    "HMAC",
    key,
    base64UrlToBytes(encodedSignature),
    utf8(`${encodedHeader}.${encodedPayload}`),
  );
  if (!validSignature) throw new Error("Invalid signature.");

  const claims = JSON.parse(decodeUtf8(base64UrlToBytes(encodedPayload))) as Partial<AuthClaims>;
  const now = Math.floor(Date.now() / 1000);
  if (
    claims.iss !== env.JWT_ISSUER ||
    claims.aud !== env.JWT_AUDIENCE ||
    typeof claims.sub !== "string" ||
    !/^\d+$/u.test(claims.sub) ||
    (claims.role !== "Student" && claims.role !== "Admin") ||
    typeof claims.iat !== "number" ||
    typeof claims.exp !== "number" ||
    claims.exp <= now
  ) {
    throw new Error("Invalid claims.");
  }

  return claims as AuthClaims;
}
