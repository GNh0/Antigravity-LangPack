'use strict';

const fs = require('fs');
const crypto = require('crypto');

/**
 * 순수 Node.js ASAR 리더/패처 (외부 의존성 없음)
 *
 * ASAR 바이너리 포맷 (Chromium Pickle):
 * [0..3]   uint32LE: 4 (size pickle payload size)
 * [4..7]   uint32LE: headerPickleSize (= headerJsonPickleSize + 4)
 * [8..11]  uint32LE: headerJsonPickleSize (= aligned(jsonByteLen) + 4)
 * [12..15] uint32LE: jsonByteLen
 * [16 .. 16+jsonByteLen-1] UTF-8 JSON header
 * [16+jsonByteLen .. 8+headerPickleSize-1] zero padding (4-byte aligned)
 * [8+headerPickleSize .. EOF] concatenated packed file payloads
 */

function readAsarHeader(asarPath) {
  const fd = fs.openSync(asarPath, 'r');
  try {
    const prefix = Buffer.alloc(16);
    fs.readSync(fd, prefix, 0, 16, 0);
    const headerPickleSize = prefix.readUInt32LE(4);
    const jsonByteLen = prefix.readUInt32LE(12);
    const jsonBuf = Buffer.alloc(jsonByteLen);
    fs.readSync(fd, jsonBuf, 0, jsonByteLen, 16);
    const tree = JSON.parse(jsonBuf.toString('utf8'));
    const dataOffset = 8 + headerPickleSize;
    return { tree, dataOffset, headerPickleSize, jsonByteLen };
  } finally {
    fs.closeSync(fd);
  }
}

function getFileNode(tree, relPath) {
  const parts = relPath.replace(/\\/g, '/').split('/').filter(Boolean);
  let cur = tree;
  for (const part of parts) {
    if (!cur || !cur.files || !cur.files[part]) return null;
    cur = cur.files[part];
  }
  return cur;
}

/**
 * ASAR 내부 단일 파일 읽기
 * @param {string} asarPath
 * @param {string} relPath e.g. 'dist/main.js'
 * @returns {Buffer|null}
 */
function readFileBuffer(asarPath, relPath) {
  const { tree, dataOffset } = readAsarHeader(asarPath);
  const node = getFileNode(tree, relPath);
  if (!node || node.files || node.unpacked) return null;
  const fd = fs.openSync(asarPath, 'r');
  try {
    const buf = Buffer.alloc(node.size);
    const offset = dataOffset + parseInt(node.offset, 10);
    fs.readSync(fd, buf, 0, node.size, offset);
    return buf;
  } finally {
    fs.closeSync(fd);
  }
}

function readFileText(asarPath, relPath) {
  const buf = readFileBuffer(asarPath, relPath);
  return buf ? buf.toString('utf8') : null;
}

/**
 * ASAR 내부 특정 파일들의 내용을 교체한 새 ASAR 버퍼/파일을 생성한다.
 * 기존 unpacked/executable 메타데이터 및 나머지 모든 파일의 바이트는 그대로 유지한다.
 *
 * @param {string} srcAsarPath 원본 ASAR 경로
 * @param {string} dstAsarPath 출력 ASAR 경로
 * @param {Record<string, Buffer|string>} replacements 교체할 파일 맵 (예: { 'dist/main.js': '...' })
 */
function rewriteAsar(srcAsarPath, dstAsarPath, replacements) {
  const normReplacements = new Map();
  for (const [k, v] of Object.entries(replacements)) {
    const key = k.replace(/\\/g, '/').replace(/^\/+/, '');
    normReplacements.set(key, Buffer.isBuffer(v) ? v : Buffer.from(v, 'utf8'));
  }

  const { tree, dataOffset } = readAsarHeader(srcAsarPath);
  const srcFd = fs.openSync(srcAsarPath, 'r');

  try {
    const newTree = JSON.parse(JSON.stringify(tree));
    const chunks = [];
    let nextOffset = 0;

    function cloneAndCollect(node, prefix) {
      if (node.files) {
        for (const key of Object.keys(node.files)) {
          const child = node.files[key];
          const childPath = prefix ? `${prefix}/${key}` : key;
          cloneAndCollect(child, childPath);
        }
        return;
      }

      if (node.unpacked) {
        // unpacked 파일은 app.asar.unpacked에 있으므로 payload에 포함하지 않음
        return;
      }

      if (node.link) {
        // symlink 항목은 payload 없음
        return;
      }

      let payload;
      if (normReplacements.has(prefix)) {
        payload = normReplacements.get(prefix);
        node.size = payload.length;
        // integrity 메타데이터가 기존에 있었다면 새 바이트에 맞게 갱신
        if (node.integrity && node.integrity.algorithm === 'SHA256') {
          const blockSize = node.integrity.blockSize || 4 * 1024 * 1024;
          const blocks = [];
          if (payload.length === 0) {
            blocks.push(crypto.createHash('sha256').update(Buffer.alloc(0)).digest('hex'));
          } else {
            for (let off = 0; off < payload.length; off += blockSize) {
              const slice = payload.subarray(off, Math.min(off + blockSize, payload.length));
              blocks.push(crypto.createHash('sha256').update(slice).digest('hex'));
            }
          }
          node.integrity = {
            algorithm: 'SHA256',
            hash: crypto.createHash('sha256').update(payload).digest('hex'),
            blockSize,
            blocks,
          };
        }
      } else {
        const origOffset = dataOffset + parseInt(node.offset, 10);
        payload = Buffer.alloc(node.size);
        if (node.size > 0) {
          fs.readSync(srcFd, payload, 0, node.size, origOffset);
        }
      }

      node.offset = String(nextOffset);
      chunks.push(payload);
      nextOffset += payload.length;
    }

    cloneAndCollect(newTree, '');

    const jsonBuf = Buffer.from(JSON.stringify(newTree), 'utf8');
    const padLen = (4 - (jsonBuf.length % 4)) % 4;
    const headerJsonPickleSize = 4 + jsonBuf.length + padLen;
    const headerPickleSize = 4 + headerJsonPickleSize;

    const prefix = Buffer.alloc(16);
    prefix.writeUInt32LE(4, 0);
    prefix.writeUInt32LE(headerPickleSize, 4);
    prefix.writeUInt32LE(headerJsonPickleSize, 8);
    prefix.writeUInt32LE(jsonBuf.length, 12);

    const outFd = fs.openSync(dstAsarPath, 'w');
    try {
      fs.writeSync(outFd, prefix);
      fs.writeSync(outFd, jsonBuf);
      if (padLen > 0) {
        fs.writeSync(outFd, Buffer.alloc(padLen));
      }
      for (const chunk of chunks) {
        if (chunk.length > 0) {
          fs.writeSync(outFd, chunk);
        }
      }
    } finally {
      fs.closeSync(outFd);
    }
  } finally {
    fs.closeSync(srcFd);
  }
}

/**
 * 간단한 합성 ASAR 생성 (테스트용)
 * @param {string} dstAsarPath
 * @param {Record<string, Buffer|string>} fileMap
 */
function createAsarFromMap(dstAsarPath, fileMap) {
  const tree = { files: {} };
  const chunks = [];
  let nextOffset = 0;

  for (const [rawPath, content] of Object.entries(fileMap)) {
    const parts = rawPath.replace(/\\/g, '/').split('/').filter(Boolean);
    let cur = tree;
    for (let i = 0; i < parts.length - 1; i++) {
      if (!cur.files[parts[i]]) cur.files[parts[i]] = { files: {} };
      cur = cur.files[parts[i]];
    }
    const buf = Buffer.isBuffer(content) ? content : Buffer.from(content, 'utf8');
    cur.files[parts[parts.length - 1]] = {
      size: buf.length,
      offset: String(nextOffset),
    };
    chunks.push(buf);
    nextOffset += buf.length;
  }

  const jsonBuf = Buffer.from(JSON.stringify(tree), 'utf8');
  const padLen = (4 - (jsonBuf.length % 4)) % 4;
  const headerJsonPickleSize = 4 + jsonBuf.length + padLen;
  const headerPickleSize = 4 + headerJsonPickleSize;

  const prefix = Buffer.alloc(16);
  prefix.writeUInt32LE(4, 0);
  prefix.writeUInt32LE(headerPickleSize, 4);
  prefix.writeUInt32LE(headerJsonPickleSize, 8);
  prefix.writeUInt32LE(jsonBuf.length, 12);

  const outFd = fs.openSync(dstAsarPath, 'w');
  try {
    fs.writeSync(outFd, prefix);
    fs.writeSync(outFd, jsonBuf);
    if (padLen > 0) fs.writeSync(outFd, Buffer.alloc(padLen));
    for (const chunk of chunks) {
      if (chunk.length > 0) fs.writeSync(outFd, chunk);
    }
  } finally {
    fs.closeSync(outFd);
  }
}

/** False when an entry is cut off or no longer matches its checksum. */
function isIntact(asarPath) {
  const fd = fs.openSync(asarPath, 'r');
  try {
    const { tree, dataOffset } = readAsarHeader(asarPath);
    const { size: fileSize } = fs.fstatSync(fd);
    const check = (node) => {
      if (node.files) return Object.values(node.files).every(check);
      if (node.unpacked || node.link) return true;
      const start = dataOffset + Number(node.offset);
      if (!(start + node.size <= fileSize)) return false;
      if (node.integrity?.algorithm !== 'SHA256') return true;
      const bytes = Buffer.alloc(node.size);
      if (node.size) fs.readSync(fd, bytes, 0, node.size, start);
      return crypto.createHash('sha256').update(bytes).digest('hex') === node.integrity.hash;
    };
    return check(tree);
  } catch {
    return false;
  } finally {
    fs.closeSync(fd);
  }
}

module.exports = {
  isIntact,
  readAsarHeader,
  readFileBuffer,
  readFileText,
  rewriteAsar,
  createAsarFromMap,
};
