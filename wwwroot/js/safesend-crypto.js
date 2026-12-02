// SafeSend browser encryption (Web Crypto API, AES-GCM 256).
// Plaintext envelope layout: [4-byte big-endian header length][UTF-8 JSON header][raw file bytes]
// The key is exported as base64url and placed after "#" in the link, so it is never sent to the server.
(function (global) {
    'use strict';
    const subtle = () => {
        const c = global.crypto;
        if (!c || !c.subtle) throw new Error('Secure encryption is not available. Open SafeSend over HTTPS (or localhost) in a modern browser.');
        return c.subtle;
    };

    function bytesToBase64(bytes) {
        let binary = '';
        const chunk = 0x8000;
        for (let i = 0; i < bytes.length; i += chunk) {
            binary += String.fromCharCode.apply(null, bytes.subarray(i, i + chunk));
        }
        return btoa(binary);
    }

    function base64ToBytes(text) {
        const binary = atob(text);
        const bytes = new Uint8Array(binary.length);
        for (let i = 0; i < binary.length; i++) bytes[i] = binary.charCodeAt(i);
        return bytes;
    }

    const toBase64Url = bytes => bytesToBase64(bytes).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
    function fromBase64Url(text) {
        let b64 = text.replace(/-/g, '+').replace(/_/g, '/');
        while (b64.length % 4) b64 += '=';
        return base64ToBytes(b64);
    }

    async function keyCheckFromRaw(raw) {
        return bytesToBase64(new Uint8Array(await subtle().digest('SHA-256', raw)));
    }

    async function encryptEnvelope(message, file) {
        const key = await subtle().generateKey({ name: 'AES-GCM', length: 256 }, true, ['encrypt', 'decrypt']);
        const raw = new Uint8Array(await subtle().exportKey('raw', key));
        const iv = global.crypto.getRandomValues(new Uint8Array(12));

        const fileBytes = file ? new Uint8Array(await file.arrayBuffer()) : new Uint8Array(0);
        const header = new TextEncoder().encode(JSON.stringify({
            v: 1,
            message: message || '',
            file: file ? { name: file.name, type: file.type || 'application/octet-stream', size: fileBytes.length } : null
        }));
        const plain = new Uint8Array(4 + header.length + fileBytes.length);
        new DataView(plain.buffer).setUint32(0, header.length, false);
        plain.set(header, 4);
        plain.set(fileBytes, 4 + header.length);

        const cipher = new Uint8Array(await subtle().encrypt({ name: 'AES-GCM', iv }, key, plain));
        return {
            cipherText: bytesToBase64(cipher),
            iv: bytesToBase64(iv),
            key: toBase64Url(raw),
            keyCheck: await keyCheckFromRaw(raw)
        };
    }

    async function keyCheck(keyText) {
        const raw = fromBase64Url(keyText);
        if (raw.length !== 32) throw new Error('The key in this link is incomplete.');
        return keyCheckFromRaw(raw);
    }

    async function decryptEnvelope(keyText, cipherText, ivText) {
        const raw = fromBase64Url(keyText);
        if (raw.length !== 32) throw new Error('The key in this link is incomplete.');
        const key = await subtle().importKey('raw', raw, { name: 'AES-GCM' }, false, ['decrypt']);
        let plain;
        try {
            plain = new Uint8Array(await subtle().decrypt({ name: 'AES-GCM', iv: base64ToBytes(ivText) }, key, base64ToBytes(cipherText)));
        } catch {
            throw new Error('The content could not be decrypted. The link may be damaged.');
        }
        const headerLength = new DataView(plain.buffer, plain.byteOffset, plain.byteLength).getUint32(0, false);
        if (headerLength + 4 > plain.length) throw new Error('The decrypted content is malformed.');
        const header = JSON.parse(new TextDecoder().decode(plain.subarray(4, 4 + headerLength)));
        const fileBytes = plain.slice(4 + headerLength);
        return {
            message: header.message || '',
            file: header.file ? { name: header.file.name, type: header.file.type, bytes: fileBytes } : null
        };
    }

    global.SafeSendCrypto = { encryptEnvelope, decryptEnvelope, keyCheck, bytesToBase64, base64ToBytes, toBase64Url, fromBase64Url };
})(typeof window !== 'undefined' ? window : globalThis);
