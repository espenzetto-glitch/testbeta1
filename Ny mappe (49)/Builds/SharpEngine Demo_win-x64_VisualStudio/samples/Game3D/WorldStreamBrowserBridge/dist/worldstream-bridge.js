(() => {
  var __create = Object.create;
  var __defProp = Object.defineProperty;
  var __getOwnPropDesc = Object.getOwnPropertyDescriptor;
  var __getOwnPropNames = Object.getOwnPropertyNames;
  var __getProtoOf = Object.getPrototypeOf;
  var __hasOwnProp = Object.prototype.hasOwnProperty;
  var __typeError = (msg) => {
    throw TypeError(msg);
  };
  var __defNormalProp = (obj, key, value) => key in obj ? __defProp(obj, key, { enumerable: true, configurable: true, writable: true, value }) : obj[key] = value;
  var __esm = (fn, res, err) => function __init() {
    if (err) throw err[0];
    try {
      return fn && (res = (0, fn[__getOwnPropNames(fn)[0]])(fn = 0)), res;
    } catch (e) {
      throw err = [e], e;
    }
  };
  var __commonJS = (cb, mod) => function __require() {
    try {
      return mod || (0, cb[__getOwnPropNames(cb)[0]])((mod = { exports: {} }).exports, mod), mod.exports;
    } catch (e) {
      throw mod = 0, e;
    }
  };
  var __copyProps = (to, from, except, desc) => {
    if (from && typeof from === "object" || typeof from === "function") {
      for (let key of __getOwnPropNames(from))
        if (!__hasOwnProp.call(to, key) && key !== except)
          __defProp(to, key, { get: () => from[key], enumerable: !(desc = __getOwnPropDesc(from, key)) || desc.enumerable });
    }
    return to;
  };
  var __toESM = (mod, isNodeMode, target) => (target = mod != null ? __create(__getProtoOf(mod)) : {}, __copyProps(
    // If the importer is in node compatibility mode or this is not an ESM
    // file that has been converted to a CommonJS file using a Babel-
    // compatible transform (i.e. "__esModule" has not been set), then set
    // "default" to the CommonJS "module.exports" for node compatibility.
    isNodeMode || !mod || !mod.__esModule ? __defProp(target, "default", { value: mod, enumerable: true }) : target,
    mod
  ));
  var __publicField = (obj, key, value) => __defNormalProp(obj, typeof key !== "symbol" ? key + "" : key, value);
  var __accessCheck = (obj, member, msg) => member.has(obj) || __typeError("Cannot " + msg);
  var __privateGet = (obj, member, getter) => (__accessCheck(obj, member, "read from private field"), getter ? getter.call(obj) : member.get(obj));
  var __privateAdd = (obj, member, value) => member.has(obj) ? __typeError("Cannot add the same private member more than once") : member instanceof WeakSet ? member.add(obj) : member.set(obj, value);
  var __privateSet = (obj, member, value, setter) => (__accessCheck(obj, member, "write to private field"), setter ? setter.call(obj, value) : member.set(obj, value), value);
  var __privateMethod = (obj, member, method) => (__accessCheck(obj, member, "access private method"), method);
  var __privateWrapper = (obj, member, setter, getter) => ({
    set _(value) {
      __privateSet(obj, member, value, setter);
    },
    get _() {
      return __privateGet(obj, member, getter);
    }
  });

  // ../../samples/Game3D/WorldStreamBrowserBridge/node_modules/base64-js/index.js
  var require_base64_js = __commonJS({
    "../../samples/Game3D/WorldStreamBrowserBridge/node_modules/base64-js/index.js"(exports) {
      "use strict";
      exports.byteLength = byteLength;
      exports.toByteArray = toByteArray;
      exports.fromByteArray = fromByteArray2;
      var lookup = [];
      var revLookup = [];
      var Arr = typeof Uint8Array !== "undefined" ? Uint8Array : Array;
      var code = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";
      for (i = 0, len = code.length; i < len; ++i) {
        lookup[i] = code[i];
        revLookup[code.charCodeAt(i)] = i;
      }
      var i;
      var len;
      revLookup["-".charCodeAt(0)] = 62;
      revLookup["_".charCodeAt(0)] = 63;
      function getLens(b64) {
        var len2 = b64.length;
        if (len2 % 4 > 0) {
          throw new Error("Invalid string. Length must be a multiple of 4");
        }
        var validLen = b64.indexOf("=");
        if (validLen === -1) validLen = len2;
        var placeHoldersLen = validLen === len2 ? 0 : 4 - validLen % 4;
        return [validLen, placeHoldersLen];
      }
      function byteLength(b64) {
        var lens = getLens(b64);
        var validLen = lens[0];
        var placeHoldersLen = lens[1];
        return (validLen + placeHoldersLen) * 3 / 4 - placeHoldersLen;
      }
      function _byteLength(b64, validLen, placeHoldersLen) {
        return (validLen + placeHoldersLen) * 3 / 4 - placeHoldersLen;
      }
      function toByteArray(b64) {
        var tmp;
        var lens = getLens(b64);
        var validLen = lens[0];
        var placeHoldersLen = lens[1];
        var arr = new Arr(_byteLength(b64, validLen, placeHoldersLen));
        var curByte = 0;
        var len2 = placeHoldersLen > 0 ? validLen - 4 : validLen;
        var i2;
        for (i2 = 0; i2 < len2; i2 += 4) {
          tmp = revLookup[b64.charCodeAt(i2)] << 18 | revLookup[b64.charCodeAt(i2 + 1)] << 12 | revLookup[b64.charCodeAt(i2 + 2)] << 6 | revLookup[b64.charCodeAt(i2 + 3)];
          arr[curByte++] = tmp >> 16 & 255;
          arr[curByte++] = tmp >> 8 & 255;
          arr[curByte++] = tmp & 255;
        }
        if (placeHoldersLen === 2) {
          tmp = revLookup[b64.charCodeAt(i2)] << 2 | revLookup[b64.charCodeAt(i2 + 1)] >> 4;
          arr[curByte++] = tmp & 255;
        }
        if (placeHoldersLen === 1) {
          tmp = revLookup[b64.charCodeAt(i2)] << 10 | revLookup[b64.charCodeAt(i2 + 1)] << 4 | revLookup[b64.charCodeAt(i2 + 2)] >> 2;
          arr[curByte++] = tmp >> 8 & 255;
          arr[curByte++] = tmp & 255;
        }
        return arr;
      }
      function tripletToBase64(num) {
        return lookup[num >> 18 & 63] + lookup[num >> 12 & 63] + lookup[num >> 6 & 63] + lookup[num & 63];
      }
      function encodeChunk(uint8, start, end) {
        var tmp;
        var output = [];
        for (var i2 = start; i2 < end; i2 += 3) {
          tmp = (uint8[i2] << 16 & 16711680) + (uint8[i2 + 1] << 8 & 65280) + (uint8[i2 + 2] & 255);
          output.push(tripletToBase64(tmp));
        }
        return output.join("");
      }
      function fromByteArray2(uint8) {
        var tmp;
        var len2 = uint8.length;
        var extraBytes = len2 % 3;
        var parts = [];
        var maxChunkLength = 16383;
        for (var i2 = 0, len22 = len2 - extraBytes; i2 < len22; i2 += maxChunkLength) {
          parts.push(encodeChunk(uint8, i2, i2 + maxChunkLength > len22 ? len22 : i2 + maxChunkLength));
        }
        if (extraBytes === 1) {
          tmp = uint8[len2 - 1];
          parts.push(
            lookup[tmp >> 2] + lookup[tmp << 4 & 63] + "=="
          );
        } else if (extraBytes === 2) {
          tmp = (uint8[len2 - 2] << 8) + uint8[len2 - 1];
          parts.push(
            lookup[tmp >> 10] + lookup[tmp >> 4 & 63] + lookup[tmp << 2 & 63] + "="
          );
        }
        return parts.join("");
      }
    }
  });

  // ../../samples/Game3D/WorldStreamBrowserBridge/node_modules/safe-stable-stringify/index.js
  var require_safe_stable_stringify = __commonJS({
    "../../samples/Game3D/WorldStreamBrowserBridge/node_modules/safe-stable-stringify/index.js"(exports, module) {
      "use strict";
      var { hasOwnProperty } = Object.prototype;
      var stringify3 = configure2();
      stringify3.configure = configure2;
      stringify3.stringify = stringify3;
      stringify3.default = stringify3;
      exports.stringify = stringify3;
      exports.configure = configure2;
      module.exports = stringify3;
      var strEscapeSequencesRegExp = /[\u0000-\u001f\u0022\u005c\ud800-\udfff]/;
      function strEscape(str) {
        if (str.length < 5e3 && !strEscapeSequencesRegExp.test(str)) {
          return `"${str}"`;
        }
        return JSON.stringify(str);
      }
      function sort(array, comparator) {
        if (array.length > 200 || comparator) {
          return array.sort(comparator);
        }
        for (let i = 1; i < array.length; i++) {
          const currentValue = array[i];
          let position = i;
          while (position !== 0 && array[position - 1] > currentValue) {
            array[position] = array[position - 1];
            position--;
          }
          array[position] = currentValue;
        }
        return array;
      }
      var typedArrayPrototypeGetSymbolToStringTag = Object.getOwnPropertyDescriptor(
        Object.getPrototypeOf(
          Object.getPrototypeOf(
            new Int8Array()
          )
        ),
        Symbol.toStringTag
      ).get;
      function isTypedArrayWithEntries(value) {
        return typedArrayPrototypeGetSymbolToStringTag.call(value) !== void 0 && value.length !== 0;
      }
      function stringifyTypedArray(array, separator, maximumBreadth) {
        if (array.length < maximumBreadth) {
          maximumBreadth = array.length;
        }
        const whitespace = separator === "," ? "" : " ";
        let res = `"0":${whitespace}${array[0]}`;
        for (let i = 1; i < maximumBreadth; i++) {
          res += `${separator}"${i}":${whitespace}${array[i]}`;
        }
        return res;
      }
      function getCircularValueOption(options) {
        if (hasOwnProperty.call(options, "circularValue")) {
          const circularValue = options.circularValue;
          if (typeof circularValue === "string") {
            return `"${circularValue}"`;
          }
          if (circularValue == null) {
            return circularValue;
          }
          if (circularValue === Error || circularValue === TypeError) {
            return {
              toString() {
                throw new TypeError("Converting circular structure to JSON");
              }
            };
          }
          throw new TypeError('The "circularValue" argument must be of type string or the value null or undefined');
        }
        return '"[Circular]"';
      }
      function getDeterministicOption(options) {
        let value;
        if (hasOwnProperty.call(options, "deterministic")) {
          value = options.deterministic;
          if (typeof value !== "boolean" && typeof value !== "function") {
            throw new TypeError('The "deterministic" argument must be of type boolean or comparator function');
          }
        }
        return value === void 0 ? true : value;
      }
      function getBooleanOption(options, key) {
        let value;
        if (hasOwnProperty.call(options, key)) {
          value = options[key];
          if (typeof value !== "boolean") {
            throw new TypeError(`The "${key}" argument must be of type boolean`);
          }
        }
        return value === void 0 ? true : value;
      }
      function getPositiveIntegerOption(options, key) {
        let value;
        if (hasOwnProperty.call(options, key)) {
          value = options[key];
          if (typeof value !== "number") {
            throw new TypeError(`The "${key}" argument must be of type number`);
          }
          if (!Number.isInteger(value)) {
            throw new TypeError(`The "${key}" argument must be an integer`);
          }
          if (value < 1) {
            throw new RangeError(`The "${key}" argument must be >= 1`);
          }
        }
        return value === void 0 ? Infinity : value;
      }
      function getItemCount(number) {
        if (number === 1) {
          return "1 item";
        }
        return `${number} items`;
      }
      function getUniqueReplacerSet(replacerArray) {
        const replacerSet = /* @__PURE__ */ new Set();
        for (const value of replacerArray) {
          if (typeof value === "string" || typeof value === "number") {
            replacerSet.add(String(value));
          }
        }
        return replacerSet;
      }
      function getStrictOption(options) {
        if (hasOwnProperty.call(options, "strict")) {
          const value = options.strict;
          if (typeof value !== "boolean") {
            throw new TypeError('The "strict" argument must be of type boolean');
          }
          if (value) {
            return (value2) => {
              let message = `Object can not safely be stringified. Received type ${typeof value2}`;
              if (typeof value2 !== "function") message += ` (${value2.toString()})`;
              throw new Error(message);
            };
          }
        }
      }
      function configure2(options) {
        options = { ...options };
        const fail = getStrictOption(options);
        if (fail) {
          if (options.bigint === void 0) {
            options.bigint = false;
          }
          if (!("circularValue" in options)) {
            options.circularValue = Error;
          }
        }
        const circularValue = getCircularValueOption(options);
        const bigint = getBooleanOption(options, "bigint");
        const deterministic = getDeterministicOption(options);
        const comparator = typeof deterministic === "function" ? deterministic : void 0;
        const maximumDepth = getPositiveIntegerOption(options, "maximumDepth");
        const maximumBreadth = getPositiveIntegerOption(options, "maximumBreadth");
        function stringifyFnReplacer(key, parent, stack, replacer, spacer, indentation) {
          let value = parent[key];
          if (typeof value === "object" && value !== null && typeof value.toJSON === "function") {
            value = value.toJSON(key);
          }
          value = replacer.call(parent, key, value);
          switch (typeof value) {
            case "string":
              return strEscape(value);
            case "object": {
              if (value === null) {
                return "null";
              }
              if (stack.indexOf(value) !== -1) {
                return circularValue;
              }
              let res = "";
              let join = ",";
              const originalIndentation = indentation;
              if (Array.isArray(value)) {
                if (value.length === 0) {
                  return "[]";
                }
                if (maximumDepth < stack.length + 1) {
                  return '"[Array]"';
                }
                stack.push(value);
                if (spacer !== "") {
                  indentation += spacer;
                  res += `
${indentation}`;
                  join = `,
${indentation}`;
                }
                const maximumValuesToStringify = Math.min(value.length, maximumBreadth);
                let i = 0;
                for (; i < maximumValuesToStringify - 1; i++) {
                  const tmp2 = stringifyFnReplacer(String(i), value, stack, replacer, spacer, indentation);
                  res += tmp2 !== void 0 ? tmp2 : "null";
                  res += join;
                }
                const tmp = stringifyFnReplacer(String(i), value, stack, replacer, spacer, indentation);
                res += tmp !== void 0 ? tmp : "null";
                if (value.length - 1 > maximumBreadth) {
                  const removedKeys = value.length - maximumBreadth - 1;
                  res += `${join}"... ${getItemCount(removedKeys)} not stringified"`;
                }
                if (spacer !== "") {
                  res += `
${originalIndentation}`;
                }
                stack.pop();
                return `[${res}]`;
              }
              let keys = Object.keys(value);
              const keyLength = keys.length;
              if (keyLength === 0) {
                return "{}";
              }
              if (maximumDepth < stack.length + 1) {
                return '"[Object]"';
              }
              let whitespace = "";
              let separator = "";
              if (spacer !== "") {
                indentation += spacer;
                join = `,
${indentation}`;
                whitespace = " ";
              }
              const maximumPropertiesToStringify = Math.min(keyLength, maximumBreadth);
              if (deterministic && !isTypedArrayWithEntries(value)) {
                keys = sort(keys, comparator);
              }
              stack.push(value);
              for (let i = 0; i < maximumPropertiesToStringify; i++) {
                const key2 = keys[i];
                const tmp = stringifyFnReplacer(key2, value, stack, replacer, spacer, indentation);
                if (tmp !== void 0) {
                  res += `${separator}${strEscape(key2)}:${whitespace}${tmp}`;
                  separator = join;
                }
              }
              if (keyLength > maximumBreadth) {
                const removedKeys = keyLength - maximumBreadth;
                res += `${separator}"...":${whitespace}"${getItemCount(removedKeys)} not stringified"`;
                separator = join;
              }
              if (spacer !== "" && separator.length > 1) {
                res = `
${indentation}${res}
${originalIndentation}`;
              }
              stack.pop();
              return `{${res}}`;
            }
            case "number":
              return isFinite(value) ? String(value) : fail ? fail(value) : "null";
            case "boolean":
              return value === true ? "true" : "false";
            case "undefined":
              return void 0;
            case "bigint":
              if (bigint) {
                return String(value);
              }
            // fallthrough
            default:
              return fail ? fail(value) : void 0;
          }
        }
        function stringifyArrayReplacer(key, value, stack, replacer, spacer, indentation) {
          if (typeof value === "object" && value !== null && typeof value.toJSON === "function") {
            value = value.toJSON(key);
          }
          switch (typeof value) {
            case "string":
              return strEscape(value);
            case "object": {
              if (value === null) {
                return "null";
              }
              if (stack.indexOf(value) !== -1) {
                return circularValue;
              }
              const originalIndentation = indentation;
              let res = "";
              let join = ",";
              if (Array.isArray(value)) {
                if (value.length === 0) {
                  return "[]";
                }
                if (maximumDepth < stack.length + 1) {
                  return '"[Array]"';
                }
                stack.push(value);
                if (spacer !== "") {
                  indentation += spacer;
                  res += `
${indentation}`;
                  join = `,
${indentation}`;
                }
                const maximumValuesToStringify = Math.min(value.length, maximumBreadth);
                let i = 0;
                for (; i < maximumValuesToStringify - 1; i++) {
                  const tmp2 = stringifyArrayReplacer(String(i), value[i], stack, replacer, spacer, indentation);
                  res += tmp2 !== void 0 ? tmp2 : "null";
                  res += join;
                }
                const tmp = stringifyArrayReplacer(String(i), value[i], stack, replacer, spacer, indentation);
                res += tmp !== void 0 ? tmp : "null";
                if (value.length - 1 > maximumBreadth) {
                  const removedKeys = value.length - maximumBreadth - 1;
                  res += `${join}"... ${getItemCount(removedKeys)} not stringified"`;
                }
                if (spacer !== "") {
                  res += `
${originalIndentation}`;
                }
                stack.pop();
                return `[${res}]`;
              }
              stack.push(value);
              let whitespace = "";
              if (spacer !== "") {
                indentation += spacer;
                join = `,
${indentation}`;
                whitespace = " ";
              }
              let separator = "";
              for (const key2 of replacer) {
                const tmp = stringifyArrayReplacer(key2, value[key2], stack, replacer, spacer, indentation);
                if (tmp !== void 0) {
                  res += `${separator}${strEscape(key2)}:${whitespace}${tmp}`;
                  separator = join;
                }
              }
              if (spacer !== "" && separator.length > 1) {
                res = `
${indentation}${res}
${originalIndentation}`;
              }
              stack.pop();
              return `{${res}}`;
            }
            case "number":
              return isFinite(value) ? String(value) : fail ? fail(value) : "null";
            case "boolean":
              return value === true ? "true" : "false";
            case "undefined":
              return void 0;
            case "bigint":
              if (bigint) {
                return String(value);
              }
            // fallthrough
            default:
              return fail ? fail(value) : void 0;
          }
        }
        function stringifyIndent(key, value, stack, spacer, indentation) {
          switch (typeof value) {
            case "string":
              return strEscape(value);
            case "object": {
              if (value === null) {
                return "null";
              }
              if (typeof value.toJSON === "function") {
                value = value.toJSON(key);
                if (typeof value !== "object") {
                  return stringifyIndent(key, value, stack, spacer, indentation);
                }
                if (value === null) {
                  return "null";
                }
              }
              if (stack.indexOf(value) !== -1) {
                return circularValue;
              }
              const originalIndentation = indentation;
              if (Array.isArray(value)) {
                if (value.length === 0) {
                  return "[]";
                }
                if (maximumDepth < stack.length + 1) {
                  return '"[Array]"';
                }
                stack.push(value);
                indentation += spacer;
                let res2 = `
${indentation}`;
                const join2 = `,
${indentation}`;
                const maximumValuesToStringify = Math.min(value.length, maximumBreadth);
                let i = 0;
                for (; i < maximumValuesToStringify - 1; i++) {
                  const tmp2 = stringifyIndent(String(i), value[i], stack, spacer, indentation);
                  res2 += tmp2 !== void 0 ? tmp2 : "null";
                  res2 += join2;
                }
                const tmp = stringifyIndent(String(i), value[i], stack, spacer, indentation);
                res2 += tmp !== void 0 ? tmp : "null";
                if (value.length - 1 > maximumBreadth) {
                  const removedKeys = value.length - maximumBreadth - 1;
                  res2 += `${join2}"... ${getItemCount(removedKeys)} not stringified"`;
                }
                res2 += `
${originalIndentation}`;
                stack.pop();
                return `[${res2}]`;
              }
              let keys = Object.keys(value);
              const keyLength = keys.length;
              if (keyLength === 0) {
                return "{}";
              }
              if (maximumDepth < stack.length + 1) {
                return '"[Object]"';
              }
              indentation += spacer;
              const join = `,
${indentation}`;
              let res = "";
              let separator = "";
              let maximumPropertiesToStringify = Math.min(keyLength, maximumBreadth);
              if (isTypedArrayWithEntries(value)) {
                res += stringifyTypedArray(value, join, maximumBreadth);
                keys = keys.slice(value.length);
                maximumPropertiesToStringify -= value.length;
                separator = join;
              }
              if (deterministic) {
                keys = sort(keys, comparator);
              }
              stack.push(value);
              for (let i = 0; i < maximumPropertiesToStringify; i++) {
                const key2 = keys[i];
                const tmp = stringifyIndent(key2, value[key2], stack, spacer, indentation);
                if (tmp !== void 0) {
                  res += `${separator}${strEscape(key2)}: ${tmp}`;
                  separator = join;
                }
              }
              if (keyLength > maximumBreadth) {
                const removedKeys = keyLength - maximumBreadth;
                res += `${separator}"...": "${getItemCount(removedKeys)} not stringified"`;
                separator = join;
              }
              if (separator !== "") {
                res = `
${indentation}${res}
${originalIndentation}`;
              }
              stack.pop();
              return `{${res}}`;
            }
            case "number":
              return isFinite(value) ? String(value) : fail ? fail(value) : "null";
            case "boolean":
              return value === true ? "true" : "false";
            case "undefined":
              return void 0;
            case "bigint":
              if (bigint) {
                return String(value);
              }
            // fallthrough
            default:
              return fail ? fail(value) : void 0;
          }
        }
        function stringifySimple(key, value, stack) {
          switch (typeof value) {
            case "string":
              return strEscape(value);
            case "object": {
              if (value === null) {
                return "null";
              }
              if (typeof value.toJSON === "function") {
                value = value.toJSON(key);
                if (typeof value !== "object") {
                  return stringifySimple(key, value, stack);
                }
                if (value === null) {
                  return "null";
                }
              }
              if (stack.indexOf(value) !== -1) {
                return circularValue;
              }
              let res = "";
              const hasLength = value.length !== void 0;
              if (hasLength && Array.isArray(value)) {
                if (value.length === 0) {
                  return "[]";
                }
                if (maximumDepth < stack.length + 1) {
                  return '"[Array]"';
                }
                stack.push(value);
                const maximumValuesToStringify = Math.min(value.length, maximumBreadth);
                let i = 0;
                for (; i < maximumValuesToStringify - 1; i++) {
                  const tmp2 = stringifySimple(String(i), value[i], stack);
                  res += tmp2 !== void 0 ? tmp2 : "null";
                  res += ",";
                }
                const tmp = stringifySimple(String(i), value[i], stack);
                res += tmp !== void 0 ? tmp : "null";
                if (value.length - 1 > maximumBreadth) {
                  const removedKeys = value.length - maximumBreadth - 1;
                  res += `,"... ${getItemCount(removedKeys)} not stringified"`;
                }
                stack.pop();
                return `[${res}]`;
              }
              let keys = Object.keys(value);
              const keyLength = keys.length;
              if (keyLength === 0) {
                return "{}";
              }
              if (maximumDepth < stack.length + 1) {
                return '"[Object]"';
              }
              let separator = "";
              let maximumPropertiesToStringify = Math.min(keyLength, maximumBreadth);
              if (hasLength && isTypedArrayWithEntries(value)) {
                res += stringifyTypedArray(value, ",", maximumBreadth);
                keys = keys.slice(value.length);
                maximumPropertiesToStringify -= value.length;
                separator = ",";
              }
              if (deterministic) {
                keys = sort(keys, comparator);
              }
              stack.push(value);
              for (let i = 0; i < maximumPropertiesToStringify; i++) {
                const key2 = keys[i];
                const tmp = stringifySimple(key2, value[key2], stack);
                if (tmp !== void 0) {
                  res += `${separator}${strEscape(key2)}:${tmp}`;
                  separator = ",";
                }
              }
              if (keyLength > maximumBreadth) {
                const removedKeys = keyLength - maximumBreadth;
                res += `${separator}"...":"${getItemCount(removedKeys)} not stringified"`;
              }
              stack.pop();
              return `{${res}}`;
            }
            case "number":
              return isFinite(value) ? String(value) : fail ? fail(value) : "null";
            case "boolean":
              return value === true ? "true" : "false";
            case "undefined":
              return void 0;
            case "bigint":
              if (bigint) {
                return String(value);
              }
            // fallthrough
            default:
              return fail ? fail(value) : void 0;
          }
        }
        function stringify4(value, replacer, space) {
          if (arguments.length > 1) {
            let spacer = "";
            if (typeof space === "number") {
              spacer = " ".repeat(Math.min(space, 10));
            } else if (typeof space === "string") {
              spacer = space.slice(0, 10);
            }
            if (replacer != null) {
              if (typeof replacer === "function") {
                return stringifyFnReplacer("", { "": value }, [], replacer, spacer, "");
              }
              if (Array.isArray(replacer)) {
                return stringifyArrayReplacer("", value, [], getUniqueReplacerSet(replacer), spacer, "");
              }
            }
            if (spacer.length !== 0) {
              return stringifyIndent("", value, [], spacer, "");
            }
          }
          return stringifySimple("", value, []);
        }
        return stringify4;
      }
    }
  });

  // ../../samples/Game3D/WorldStreamBrowserBridge/node_modules/safe-stable-stringify/esm/wrapper.js
  var import__, configure, stringify;
  var init_wrapper = __esm({
    "../../samples/Game3D/WorldStreamBrowserBridge/node_modules/safe-stable-stringify/esm/wrapper.js"() {
      import__ = __toESM(require_safe_stable_stringify(), 1);
      configure = import__.default.configure;
      stringify = import__.default;
    }
  });

  // ../../samples/Game3D/WorldStreamBrowserBridge/node_modules/spacetimedb/dist/index.browser.mjs
  function deepEqual(obj1, obj2) {
    if (obj1 === obj2) return true;
    if (typeof obj1 !== "object" || obj1 === null || typeof obj2 !== "object" || obj2 === null) {
      return false;
    }
    let firstKey = 0;
    if (obj1 instanceof Uint8Array && obj2 instanceof Uint8Array) {
      if (obj1.length !== obj2.length) return false;
      for (let i = 0; i < obj1.length; i++) {
        if (obj1[i] !== obj2[i]) return false;
      }
      firstKey = obj1.length;
    }
    const keys1 = Object.keys(obj1);
    const keys2 = Object.keys(obj2);
    if (keys1.length !== keys2.length) return false;
    const values1 = obj1;
    const values2 = obj2;
    for (let i = firstKey; i < keys1.length; i++) {
      const key = keys1[i];
      if (!Object.prototype.propertyIsEnumerable.call(obj2, key) || !deepEqual(values1[key], values2[key])) {
        return false;
      }
    }
    return true;
  }
  function uint8ArrayToHexString(array) {
    return Array.prototype.map.call(array.reverse(), (x) => ("00" + x.toString(16)).slice(-2)).join("");
  }
  function uint8ArrayToU128(array) {
    if (array.length != 16) {
      throw new Error(`Uint8Array is not 16 bytes long: ${array}`);
    }
    return new BinaryReader(array).readU128();
  }
  function uint8ArrayToU256(array) {
    if (array.length != 32) {
      throw new Error(`Uint8Array is not 32 bytes long: [${array}]`);
    }
    return new BinaryReader(array).readU256();
  }
  function hexStringToUint8Array(str) {
    if (str.startsWith("0x")) {
      str = str.slice(2);
    }
    const matches = str.match(/.{1,2}/g) || [];
    const data = Uint8Array.from(
      matches.map((byte) => parseInt(byte, 16))
    );
    return data.reverse();
  }
  function hexStringToU128(str) {
    return uint8ArrayToU128(hexStringToUint8Array(str));
  }
  function hexStringToU256(str) {
    return uint8ArrayToU256(hexStringToUint8Array(str));
  }
  function u128ToUint8Array(data) {
    const writer = new BinaryWriter(16);
    writer.writeU128(data);
    return writer.getBuffer();
  }
  function u128ToHexString(data) {
    return uint8ArrayToHexString(u128ToUint8Array(data));
  }
  function u256ToUint8Array(data) {
    const writer = new BinaryWriter(32);
    writer.writeU256(data);
    return writer.getBuffer();
  }
  function u256ToHexString(data) {
    return uint8ArrayToHexString(u256ToUint8Array(data));
  }
  function coerceToBigInt(value, what) {
    if (typeof value === "bigint") return value;
    if (typeof value === "number") return BigInt(value);
    if (typeof value === "string" && value.trim() !== "") return BigInt(value);
    throw new TypeError(
      `Cannot convert ${typeof value} to ${what}: expected bigint, integer number, or decimal string`
    );
  }
  function toPascalCase(s) {
    const str = toCamelCase(s);
    return str.charAt(0).toUpperCase() + str.slice(1);
  }
  function toCamelCase(s) {
    const str = s.replace(/[-_]+/g, "_").replace(/_([a-zA-Z0-9])/g, (_, c) => c.toUpperCase());
    return str.charAt(0).toLowerCase() + str.slice(1);
  }
  function bindCall(f) {
    return Function.prototype.call.bind(f);
  }
  function toSql(q) {
    return q.toSql();
  }
  function createTableRefFromDef(tableDef) {
    return new TableRefImpl(tableDef);
  }
  function makeQueryBuilder(schema2) {
    const qb = /* @__PURE__ */ Object.create(null);
    for (const table2 of Object.values(schema2.tables)) {
      const ref = createTableRefFromDef(
        table2
      );
      qb[table2.accessorName] = ref;
    }
    return Object.freeze(qb);
  }
  function makeFromBuilder(tables2) {
    const result = /* @__PURE__ */ Object.create(null);
    const namespaces = /* @__PURE__ */ Object.create(
      null
    );
    for (const table2 of Object.values(tables2)) {
      const dotIdx = table2.sourceName.indexOf(".");
      if (dotIdx === -1) {
        result[table2.accessorName] = createTableRefFromDef(table2);
      } else {
        const ns = table2.sourceName.slice(0, dotIdx);
        const key = table2.sourceName.slice(dotIdx + 1);
        (namespaces[ns] ?? (namespaces[ns] = /* @__PURE__ */ Object.create(null)))[key] = createTableRefFromDef(
          table2
        );
      }
    }
    for (const [ns, nsTables] of Object.entries(namespaces)) {
      result[ns] = Object.freeze(nsTables);
    }
    return Object.freeze(result);
  }
  function createRowExpr(tableDef) {
    const row = {};
    for (const columnName of Object.keys(tableDef.columns)) {
      const columnBuilder = tableDef.columns[columnName];
      const column = new ColumnExpression(
        tableDef.sourceName,
        columnName,
        columnBuilder.typeBuilder.algebraicType,
        columnBuilder.columnMetadata.name
      );
      row[columnName] = Object.freeze(column);
    }
    return Object.freeze(row);
  }
  function renderSelectSqlWithJoins(table2, where, extraClauses = []) {
    const quotedTable = quoteIdentifier(table2.sourceName);
    const sql = `SELECT * FROM ${quotedTable}`;
    const clauses = [];
    if (where) clauses.push(booleanExprToSql(where));
    clauses.push(...extraClauses);
    if (clauses.length === 0) return sql;
    const whereSql = clauses.length === 1 ? clauses[0] : clauses.map(wrapInParens).join(" AND ");
    return `${sql} WHERE ${whereSql}`;
  }
  function literal(value) {
    return { type: "literal", value };
  }
  function normalizeValue(val) {
    if (val.type === "literal")
      return val;
    if (typeof val === "object" && val != null && "type" in val && val.type === "column") {
      return val;
    }
    return literal(val);
  }
  function normalizePredicateExpr(value) {
    if (value instanceof BooleanExpr) return value;
    if (typeof value === "boolean") {
      return new BooleanExpr({
        type: "eq",
        left: literal(value),
        right: literal(true)
      });
    }
    return new BooleanExpr({
      type: "eq",
      left: value,
      right: literal(true)
    });
  }
  function booleanExprToSql(expr, tableAlias) {
    const data = expr instanceof BooleanExpr ? expr.data : expr;
    switch (data.type) {
      case "eq":
        return `${valueExprToSql(data.left)} = ${valueExprToSql(data.right)}`;
      case "ne":
        return `${valueExprToSql(data.left)} <> ${valueExprToSql(data.right)}`;
      case "gt":
        return `${valueExprToSql(data.left)} > ${valueExprToSql(data.right)}`;
      case "gte":
        return `${valueExprToSql(data.left)} >= ${valueExprToSql(data.right)}`;
      case "lt":
        return `${valueExprToSql(data.left)} < ${valueExprToSql(data.right)}`;
      case "lte":
        return `${valueExprToSql(data.left)} <= ${valueExprToSql(data.right)}`;
      case "and":
        return data.clauses.map((c) => booleanExprToSql(c)).map(wrapInParens).join(" AND ");
      case "or":
        return data.clauses.map((c) => booleanExprToSql(c)).map(wrapInParens).join(" OR ");
      case "not":
        return `NOT ${wrapInParens(booleanExprToSql(data.clause))}`;
    }
  }
  function wrapInParens(sql) {
    return `(${sql})`;
  }
  function valueExprToSql(expr, tableAlias) {
    if (isLiteralExpr(expr)) {
      return literalValueToSql(expr.value);
    }
    const table2 = expr.table;
    return `${quoteIdentifier(table2)}.${quoteIdentifier(expr.columnName)}`;
  }
  function literalValueToSql(value) {
    if (value === null || value === void 0) {
      return "NULL";
    }
    if (value instanceof Identity || value instanceof ConnectionId || value instanceof Uuid) {
      return `0x${value.toHexString()}`;
    }
    if (value instanceof Timestamp) {
      return `'${value.toISOString()}'`;
    }
    switch (typeof value) {
      case "number":
      case "bigint":
        return String(value);
      case "boolean":
        return value ? "TRUE" : "FALSE";
      case "string":
        return `'${value.replace(/'/g, "''")}'`;
      default:
        return `'${JSON.stringify(value).replace(/'/g, "''")}'`;
    }
  }
  function quoteIdentifier(name) {
    return name.split(".").map((part) => `"${part.replace(/"/g, '""')}"`).join(".");
  }
  function isLiteralExpr(expr) {
    return expr.type === "literal";
  }
  function accessorSlot(root, accessorName) {
    const path = accessorName.split(".");
    const leaf = path.pop();
    let target = root;
    for (const segment of path) {
      target = target[segment] ?? (target[segment] = /* @__PURE__ */ Object.create(null));
    }
    return [target, leaf];
  }
  function set(x, t2) {
    return { ...x, ...t2 };
  }
  function comparePreReleases(a, b) {
    const len = Math.min(a.length, b.length);
    for (let i = 0; i < len; i++) {
      const aPart = a[i];
      const bPart = b[i];
      if (aPart === bPart) continue;
      if (typeof aPart === "number" && typeof bPart === "number") {
        return aPart - bPart;
      }
      if (typeof aPart === "string" && typeof bPart === "string") {
        return aPart.localeCompare(bPart);
      }
      return typeof aPart === "string" ? 1 : -1;
    }
    return a.length - b.length;
  }
  function ensureMinimumVersionOrThrow(versionString) {
    if (versionString === void 0) {
      throw new Error(versionErrorMessage(versionString));
    }
    const version = SemanticVersion.parseVersionString(versionString);
    if (version.compare(_MINIMUM_CLI_VERSION) < 0) {
      throw new Error(versionErrorMessage(versionString));
    }
  }
  function versionErrorMessage(incompatibleVersion) {
    return `Module code was generated with an incompatible version of the spacetimedb cli (${incompatibleVersion}). Update the cli version to at least ${_MINIMUM_CLI_VERSION.toString()} and regenerate the bindings. You can upgrade to the latest cli version by running: spacetime version upgrade`;
  }
  async function decompress(buffer, type, chunkSize = 128 * 1024) {
    let offset = 0;
    const readableStream = new ReadableStream({
      pull(controller) {
        if (offset < buffer.length) {
          const chunk = buffer.subarray(
            offset,
            Math.min(offset + chunkSize, buffer.length)
          );
          controller.enqueue(chunk);
          offset += chunkSize;
        } else {
          controller.close();
        }
      }
    });
    const decompressionStream = new DecompressionStream(type);
    const decompressedStream = readableStream.pipeThrough(decompressionStream);
    const reader = decompressedStream.getReader();
    const chunks = [];
    let totalLength = 0;
    let result;
    while (!(result = await reader.read()).done) {
      chunks.push(result.value);
      totalLength += result.value.length;
    }
    const decompressedArray = new Uint8Array(totalLength);
    let chunkOffset = 0;
    for (const chunk of chunks) {
      decompressedArray.set(chunk, chunkOffset);
      chunkOffset += chunk.length;
    }
    return decompressedArray;
  }
  async function resolveWS() {
    if (typeof WebSocket !== "undefined") {
      return WebSocket;
    }
    const dynamicImport = new Function("m", "return import(m)");
    try {
      const { WebSocket: UndiciWS } = await dynamicImport("undici");
      return UndiciWS;
    } catch (err) {
      stdbLogger(
        "warn",
        "[spacetimedb-sdk] No global WebSocket found. On Node 18\u201321, please install `undici` (npm install undici) to enable WebSocket support."
      );
      throw err;
    }
  }
  async function openWebSocket({
    url,
    nameOrAddress,
    wsProtocol,
    authToken,
    compression,
    lightMode,
    confirmedReads,
    connectionId,
    sessionId
  }) {
    const headers = new Headers();
    const WS = await resolveWS();
    let temporaryAuthToken;
    if (authToken) {
      headers.set("Authorization", `Bearer ${authToken}`);
      const tokenUrl = new URL("v1/identity/websocket-token", url);
      tokenUrl.protocol = url.protocol === "wss:" ? "https:" : "http:";
      const response = await fetch(tokenUrl, { method: "POST", headers });
      if (response.ok) {
        const { token } = await response.json();
        temporaryAuthToken = token;
      } else {
        throw new WebSocketTokenError(response.status, response.statusText);
      }
    }
    const databaseUrl = new URL(`v1/database/${nameOrAddress}/subscribe`, url);
    if (temporaryAuthToken) {
      databaseUrl.searchParams.set("token", temporaryAuthToken);
    }
    databaseUrl.searchParams.set(
      "compression",
      { gzip: "Gzip", brotli: "Brotli", none: "None" }[compression] ?? "None"
    );
    if (lightMode) {
      databaseUrl.searchParams.set("light", "true");
    }
    if (confirmedReads !== void 0) {
      databaseUrl.searchParams.set("confirmed", confirmedReads.toString());
    }
    if (connectionId) {
      databaseUrl.searchParams.set("connection_id", connectionId);
    }
    if (sessionId) {
      databaseUrl.searchParams.set("session_id", sessionId);
    }
    const ws = new WS(databaseUrl.toString(), wsProtocol);
    ws.binaryType = "arraybuffer";
    return ws;
  }
  function normalizeWsProtocol(protocol) {
    if (protocol === V3_WS_PROTOCOL) {
      return V3_WS_PROTOCOL;
    }
    if (protocol === "" || protocol === V2_WS_PROTOCOL) {
      return V2_WS_PROTOCOL;
    }
    stdbLogger(
      "warn",
      `Unexpected websocket subprotocol "${protocol}", falling back to ${V2_WS_PROTOCOL}.`
    );
    return V2_WS_PROTOCOL;
  }
  function ensureMessages(messages) {
    if (messages.length === 0) {
      throw new RangeError(EMPTY_V3_PAYLOAD_ERR);
    }
  }
  function ensureMessageCount(messages, messageCount) {
    ensureMessages(messages);
    if (messageCount < 1 || messageCount > messages.length) {
      throw new RangeError(
        `v3 websocket payload requested ${messageCount} messages from ${messages.length}`
      );
    }
  }
  function concatenateMessagesV3(writer, messages, messageCount = messages.length) {
    ensureMessageCount(messages, messageCount);
    writer.clear();
    for (let i = 0; i < messageCount; i++) {
      writer.writeBytes(messages[i]);
    }
    return writer.getBuffer();
  }
  function countClientMessagesForV3Frame(messages, maxFrameBytes) {
    ensureMessages(messages);
    const firstMessage = messages[0];
    if (firstMessage.length > maxFrameBytes) {
      return 1;
    }
    let count = 1;
    let frameSize = firstMessage.length;
    while (count < messages.length) {
      const nextMessage = messages[count];
      const nextFrameSize = frameSize + nextMessage.length;
      if (nextFrameSize > maxFrameBytes) {
        break;
      }
      frameSize = nextFrameSize;
      count += 1;
    }
    return count;
  }
  function encodeClientMessagesV3(writer, messages, messageCount = messages.length) {
    return concatenateMessagesV3(writer, messages, messageCount);
  }
  function forEachServerMessageV3(reader, data, visit) {
    reader.reset(data);
    if (reader.remaining === 0) {
      throw new RangeError(EMPTY_V3_PAYLOAD_ERR);
    }
    let count = 0;
    while (reader.remaining > 0) {
      visit(ServerMessage.deserialize(reader));
      count += 1;
    }
    return count;
  }
  function resolveReconnectPolicy(options = {}) {
    let {
      minDelayMs = RECONNECT_INITIAL_DELAY_MS,
      maxDelayMs = RECONNECT_MAX_DELAY_MS
    } = options;
    if (!(minDelayMs >= RECONNECT_MIN_DELAY_FLOOR_MS)) {
      stdbLogger(
        "warn",
        `Reconnect minDelayMs ${minDelayMs} is below the ${RECONNECT_MIN_DELAY_FLOOR_MS} ms floor; using ${RECONNECT_MIN_DELAY_FLOOR_MS} ms.`
      );
      minDelayMs = RECONNECT_MIN_DELAY_FLOOR_MS;
    }
    const maxFloor = Math.max(RECONNECT_MAX_DELAY_FLOOR_MS, minDelayMs);
    if (!(maxDelayMs >= maxFloor)) {
      stdbLogger(
        "warn",
        `Reconnect maxDelayMs ${maxDelayMs} is below the ${maxFloor} ms floor; using ${maxFloor} ms.`
      );
      maxDelayMs = maxFloor;
    }
    return { minDelayMs, maxDelayMs };
  }
  function computeReconnectDelayMs(attempt, random = Math.random, { minDelayMs, maxDelayMs } = DEFAULT_RECONNECT_POLICY) {
    const base = Math.min(
      minDelayMs * Math.pow(2, Math.max(0, attempt - 1)),
      maxDelayMs
    );
    const jittered = base * (1 + RECONNECT_JITTER * (2 * random() - 1));
    return Math.max(minDelayMs, Math.min(jittered, maxDelayMs));
  }
  function tokenNeedsRefresh(token, nowMs = Date.now()) {
    if (!token) {
      return true;
    }
    const claims = decodeJwtClaims(token);
    if (claims === void 0 || claims.exp === void 0) {
      return true;
    }
    const expiryMs = claims.exp * 1e3;
    const lifetimeMs = claims.iat !== void 0 ? expiryMs - claims.iat * 1e3 : void 0;
    const margin = Math.max(
      TOKEN_REFRESH_MIN_MARGIN_MS,
      lifetimeMs !== void 0 ? lifetimeMs * TOKEN_REFRESH_MARGIN_FRACTION : 0
    );
    return expiryMs - nowMs <= margin;
  }
  function errorFromEvent(value, fallbackMessage) {
    if (value instanceof Error) {
      return value;
    }
    if (typeof value === "object" && value !== null) {
      const message = "message" in value ? value.message : void 0;
      const error = "error" in value ? value.error : void 0;
      if (error instanceof Error) {
        return error;
      }
      if (typeof message === "string" && message.length > 0) {
        return new Error(message, { cause: value });
      }
    }
    return new Error(fallbackMessage, { cause: value });
  }
  function isTerminalConnectError(error) {
    return error instanceof IdentityChangedError || error instanceof WebSocketProtocolError;
  }
  function isAuthError(error) {
    return error instanceof WebSocketTokenError && (error.status === 401 || error.status === 403);
  }
  function decodeJwtClaims(token) {
    const parts = token.split(".");
    if (parts.length < 2) {
      return void 0;
    }
    try {
      const payload = parts[1].replace(/-/g, "+").replace(/_/g, "/");
      const padded = payload.padEnd(
        payload.length + (4 - payload.length % 4) % 4,
        "="
      );
      const json = typeof atob === "function" ? atob(padded) : Buffer.from(padded, "base64").toString("binary");
      const claims = JSON.parse(json);
      if (typeof claims !== "object" || claims === null) {
        return void 0;
      }
      const exp = "exp" in claims ? claims.exp : void 0;
      const iat = "iat" in claims ? claims.iat : void 0;
      return {
        exp: typeof exp === "number" && Number.isFinite(exp) ? exp : void 0,
        iat: typeof iat === "number" && Number.isFinite(iat) ? iat : void 0
      };
    } catch {
      return void 0;
    }
  }
  function createDeferred() {
    let resolve;
    let reject;
    const promise = new Promise((res, rej) => {
      resolve = res;
      reject = rej;
    });
    return { promise, resolve, reject };
  }
  function getClientMessageVariantTag(name) {
    if (ClientMessage.algebraicType.tag !== "Sum") {
      throw new TypeError("ClientMessage must be a sum type");
    }
    const tag = ClientMessage.algebraicType.value.variants.findIndex(
      (variant) => variant.name === name
    );
    if (tag === -1) {
      throw new RangeError(`Unknown ClientMessage variant: ${name}`);
    }
    return tag;
  }
  function tablesToSchema(ctx, tables2) {
    const tableDefs = /* @__PURE__ */ Object.create(null);
    for (const [accName, schema2] of Object.entries(tables2)) {
      tableDefs[accName] = tableToSchema(
        accName,
        schema2,
        schema2.tableDef(ctx, accName)
      );
    }
    return {
      tables: tableDefs
    };
  }
  function tableToSchema(accName, schema2, tableDef) {
    const getColName = (i) => schema2.rowType.algebraicType.value.elements[i].name;
    const resolvedIndexes = tableDef.indexes.map(
      (idx) => {
        const accessorName = idx.accessorName;
        if (typeof accessorName !== "string" || accessorName.length === 0) {
          throw new TypeError(
            `Index '${idx.sourceName ?? "<unknown>"}' on table '${tableDef.sourceName}' is missing accessor name`
          );
        }
        const columnIds = idx.algorithm.tag === "Direct" ? [idx.algorithm.value] : idx.algorithm.value;
        const unique = tableDef.constraints.some(
          (c) => c.data.tag === "Unique" && c.data.value.columns.every((col) => columnIds.includes(col))
        );
        const algorithm = {
          BTree: "btree",
          Hash: "hash",
          Direct: "direct"
        }[idx.algorithm.tag];
        return {
          name: accessorName,
          unique,
          algorithm,
          columns: columnIds.map(getColName)
        };
      }
    );
    return {
      // For client,`schama.tableName` will always be there as canonical name.
      // For module, if explicit name is not provided via `name`, accessor name will
      // be used, it is stored as alias in database, hence works in query builder.
      sourceName: schema2.tableName || accName,
      accessorName: accName,
      isOutbox: schema2.outbox !== void 0,
      columns: schema2.rowType.row,
      // typed as T[i]['rowType']['row'] under TablesToSchema<T>
      rowType: schema2.rowSpacetimeType,
      // Keep declarative indexes in their original shape for type-level consumers.
      indexes: schema2.idxs,
      constraints: tableDef.constraints.map((c) => ({
        name: c.sourceName,
        constraint: "unique",
        columns: c.data.value.columns.map(getColName)
      })),
      // Expose resolved runtime indexes separately so runtime users don't have to
      // reinterpret `indexes` with unsafe casts.
      resolvedIndexes,
      tableDef,
      ...tableDef.isEvent ? { isEvent: true } : {}
    };
  }
  function isUnit(typeBuilder) {
    return typeBuilder.typeName == null && typeBuilder.algebraicType.value.elements.length === 0;
  }
  function splitName(name) {
    const scope = name.split(".");
    return { sourceName: scope.pop(), scope };
  }
  function schema(tables2) {
    const ctx = new ModuleContext();
    return new Tables(tablesToSchema(ctx, tables2));
  }
  function convertToAccessorMap(arr) {
    return Object.fromEntries(
      arr.map((v) => [v.accessorName, v])
    );
  }
  function makeOutbox(receiver, row, primaryKey, scheduledOrEvent) {
    const columns = Object.entries(row.row);
    if (scheduledOrEvent)
      throw new TypeError("Outbox tables cannot be scheduled or event tables");
    const pk = primaryKey.length === 1 ? columns[primaryKey[0]][1] : void 0;
    if (!pk?.columnMetadata.isAutoIncrement || pk.typeBuilder.algebraicType.tag !== "U64") {
      throw new TypeError(
        "Outbox tables require a u64 primary key with autoInc()"
      );
    }
    const targets = columns.flatMap(
      ([, col], i) => col.columnMetadata.isTarget ? [i] : []
    );
    if (targets.length !== 1 || !deepEqual(
      columns[targets[0]][1].typeBuilder.algebraicType,
      t.identity().algebraicType
    )) {
      throw new TypeError(
        "Outbox tables require exactly one identity().target() column"
      );
    }
    const argColumns = Object.entries(receiver.params).map(([name, type]) => {
      const matches = columns.flatMap(
        ([key, col], i) => (col.columnMetadata.paramName ?? key) === name ? [i] : []
      );
      if (matches.length !== 1)
        throw new TypeError(
          `Outbox requires exactly one column for receiver parameter '${name}'`
        );
      const index = matches[0];
      if (!deepEqual(
        columns[index][1].typeBuilder.algebraicType,
        type.algebraicType
      )) {
        throw new TypeError(`Outbox column for '${name}' has the wrong type`);
      }
      return index;
    });
    const module = receiverModules.get(receiver);
    const target = columns[targets[0]][1].typeBuilder;
    if (module === void 0 || identityModules.get(target) !== module) {
      throw new TypeError(
        "Outbox target must use the selected receiver module identity() builder"
      );
    }
    return {
      targetColumn: targets[0],
      argColumns,
      remoteReducer: receiver.name,
      signatureHash: receiver.signatureHash
    };
  }
  function table(opts, row, ..._) {
    const {
      name,
      public: isPublic = false,
      cachePolicy = "required_in_memory",
      indexes: userIndexes = [],
      scheduled,
      event: isEvent = false
    } = opts;
    const colIds = /* @__PURE__ */ new Map();
    const colNameList = [];
    if (!(row instanceof RowBuilder)) {
      row = new RowBuilder(row);
    }
    row.algebraicType.value.elements.forEach((elem, i) => {
      colIds.set(elem.name, i);
      colNameList.push(elem.name);
    });
    const pk = [];
    const indexes = [];
    const constraints = [];
    const sequences = [];
    let scheduleAtCol;
    const defaultValues = [];
    for (const [name2, builder] of Object.entries(row.row)) {
      const meta = builder.columnMetadata;
      if (meta.isPrimaryKey) {
        pk.push(colIds.get(name2));
      }
      const isUnique = meta.isUnique || meta.isPrimaryKey;
      if (meta.indexType || isUnique) {
        const algo = meta.indexType ?? "btree";
        const id = colIds.get(name2);
        let algorithm;
        switch (algo) {
          case "btree":
            algorithm = RawIndexAlgorithm.BTree([id]);
            break;
          case "hash":
            algorithm = RawIndexAlgorithm.Hash([id]);
            break;
          case "direct":
            algorithm = RawIndexAlgorithm.Direct(id);
            break;
        }
        indexes.push({
          sourceName: void 0,
          // Unnamed indexes will be assigned a globally unique name
          accessorName: name2,
          algorithm
        });
      }
      if (isUnique) {
        constraints.push({
          sourceName: void 0,
          data: { tag: "Unique", value: { columns: [colIds.get(name2)] } }
        });
      }
      if (meta.isAutoIncrement) {
        sequences.push({
          sourceName: void 0,
          start: void 0,
          minValue: void 0,
          maxValue: void 0,
          column: colIds.get(name2),
          increment: 1n
        });
      }
      if (Object.prototype.hasOwnProperty.call(meta, "defaultValue")) {
        const writer = new BinaryWriter(16);
        builder.serialize(writer, meta.defaultValue);
        defaultValues.push({
          colId: colIds.get(name2),
          value: writer.getBuffer()
        });
      }
      const algebraicType = builder.typeBuilder.algebraicType;
      if (schedule_at_default.isScheduleAt(algebraicType)) {
        scheduleAtCol = colIds.get(name2);
      }
    }
    for (const indexOpts of userIndexes ?? []) {
      const accessor = indexOpts.accessor;
      if (typeof accessor !== "string" || accessor.length === 0) {
        const tableLabel = name ?? "<unnamed>";
        const indexLabel = indexOpts.name ?? "<unnamed>";
        throw new TypeError(
          `Index '${indexLabel}' on table '${tableLabel}' must define a non-empty 'accessor'`
        );
      }
      let algorithm;
      switch (indexOpts.algorithm) {
        case "btree":
          algorithm = {
            tag: "BTree",
            value: indexOpts.columns.map((c) => colIds.get(c))
          };
          break;
        case "hash":
          algorithm = {
            tag: "Hash",
            value: indexOpts.columns.map((c) => colIds.get(c))
          };
          break;
        case "direct":
          algorithm = { tag: "Direct", value: colIds.get(indexOpts.column) };
          break;
      }
      indexes.push({
        sourceName: void 0,
        accessorName: accessor,
        algorithm,
        canonicalName: indexOpts.name
      });
    }
    for (const constraintOpts of opts.constraints ?? []) {
      if (constraintOpts.constraint === "unique") {
        const data = {
          tag: "Unique",
          value: { columns: constraintOpts.columns.map((c) => colIds.get(c)) }
        };
        constraints.push({ sourceName: constraintOpts.name, data });
        continue;
      }
    }
    const productType = row.algebraicType.value;
    const schedule = scheduled && scheduleAtCol !== void 0 ? { scheduleAtCol, reducer: scheduled } : void 0;
    const receiver = opts.outbox?.receiver;
    const outbox = receiver ? makeOutbox(receiver, row, pk, !!scheduled || isEvent) : void 0;
    return {
      outbox,
      rowType: row,
      tableName: name,
      rowSpacetimeType: productType,
      tableDef: (ctx, accName) => {
        if (cachePolicy !== "required_in_memory") {
          let policy;
          switch (cachePolicy) {
            case "required_on_disk":
              policy = { tag: "RequiredOnDisk" };
              break;
            case "no_requirement":
              policy = { tag: "NoRequirement" };
              break;
            default:
              throw new TypeError(`Invalid cachePolicy: ${cachePolicy}`);
          }
          ctx.moduleDef.tableCachePolicies.push({ tableName: accName, policy });
        }
        const tableName = name ?? accName;
        if (row.typeName === void 0) {
          row.typeName = toPascalCase(tableName);
        }
        for (const index of indexes) {
          const cols = index.algorithm.tag === "Direct" ? [index.algorithm.value] : index.algorithm.value;
          const colS = cols.map((i) => colNameList[i]).join("_");
          const sourceName = index.sourceName = `${accName}_${colS}_idx_${index.algorithm.tag.toLowerCase()}`;
          const { canonicalName } = index;
          if (canonicalName !== void 0) {
            ctx.moduleDef.explicitNames.entries.push(
              ExplicitNameEntry.Index({ sourceName, canonicalName })
            );
          }
        }
        return {
          sourceName: accName,
          productTypeRef: ctx.registerTypesRecursively(row).ref,
          primaryKey: pk,
          indexes,
          constraints,
          sequences,
          tableType: { tag: "User" },
          tableAccess: { tag: isPublic ? "Public" : "Private" },
          defaultValues,
          isEvent
        };
      },
      // Preserve the declared index options as runtime data so `tableToSchema`
      // can expose them without type-smuggling.
      idxs: userIndexes,
      constraints,
      scheduleAtCol,
      schedule
    };
  }
  function reducersToSchema(reducers22) {
    const mapped = reducers22.map((r) => {
      const paramsRow = r.params.row;
      return {
        name: r.reducerName,
        // Prefer the schema's own accessorName if present at runtime; otherwise derive it.
        accessorName: r.accessorName,
        params: paramsRow,
        paramsType: r.paramsSpacetimeType
      };
    });
    const result = { reducers: mapped };
    return result;
  }
  function reducers(...args) {
    const handles = args.length === 1 && Array.isArray(args[0]) ? args[0] : args;
    return new Reducers(handles);
  }
  function reducerSchema(name, params, accessorName) {
    const paramType = {
      elements: Object.entries(params).map(([n, c]) => ({
        name: n,
        algebraicType: "typeBuilder" in c ? c.typeBuilder.algebraicType : c.algebraicType
      }))
    };
    return {
      reducerName: name,
      accessorName: accessorName ?? toCamelCase(name),
      params: new RowBuilder(params),
      paramsSpacetimeType: paramType,
      reducerDef: {
        name,
        params: paramType,
        lifecycle: void 0
      }
    };
  }
  function procedures(...args) {
    const procedures22 = args.length === 1 && Array.isArray(args[0]) ? args[0] : args;
    return { procedures: procedures22 };
  }
  var import_base64_js, textDecoder, _BinaryReader_instances, ensure_fn, _a, BinaryReader, textEncoder, ArrayBufferPrototypeTransfer, ResizableBuffer, BinaryWriter, hasOwn, _a2, TimeDuration, _a3, Timestamp, _a4, Uuid, Identity, SERIALIZERS, DESERIALIZERS, AlgebraicType, primitiveSerializers, serializeUint8Array, primitiveDeserializers, deserializeUint8Array, primitiveSizes, fixedSizePrimitives, isFixedSizeProduct, productSize, primitiveJSName, specialProductDeserializers, unitDeserializer, getElementInitializer, ProductType, SumType, ConnectionId, SenderError, InternalError, DisconnectedError, UnknownCallResultError, IdentityChangedError, ScheduleAt, Interval, Time, schedule_at_default, Option, Result, QueryBrand, isRowTypedQuery, _a5, _b, SemijoinImpl, _a6, _b2, FromBuilder, _a7, TableRefImpl, ColumnExpression, BooleanExpr, TypeBuilder, U8Builder, U16Builder, U32Builder, U64Builder, U128Builder, U256Builder, I8Builder, I16Builder, I32Builder, I64Builder, I128Builder, I256Builder, F32Builder, F64Builder, BoolBuilder, StringBuilder, ArrayBuilder, ByteArrayBuilder, OptionBuilder, ProductBuilder, ResultBuilder, UnitBuilder, RowBuilder, SumBuilderImpl, SumBuilder, SimpleSumBuilderImpl, ScheduleAtBuilder, IdentityBuilder, ConnectionIdBuilder, TimestampBuilder, TimeDurationBuilder, UuidBuilder, defaultMetadata, ColumnBuilder, U8ColumnBuilder, U16ColumnBuilder, U32ColumnBuilder, U64ColumnBuilder, U128ColumnBuilder, U256ColumnBuilder, I8ColumnBuilder, I16ColumnBuilder, I32ColumnBuilder, I64ColumnBuilder, I128ColumnBuilder, I256ColumnBuilder, F32ColumnBuilder, F64ColumnBuilder, BoolColumnBuilder, StringColumnBuilder, ArrayColumnBuilder, ByteArrayColumnBuilder, OptionColumnBuilder, ResultColumnBuilder, ProductColumnBuilder, SumColumnBuilder, SimpleSumColumnBuilder, ScheduleAtColumnBuilder, IdentityColumnBuilder, ConnectionIdColumnBuilder, TimestampColumnBuilder, TimeDurationColumnBuilder, UuidColumnBuilder, RefBuilder, enumImpl, t, BsatnRowList, CallProcedure, CallReducer, ClientMessage, EventTableRows, InitialConnection, OneOffQuery, OneOffQueryResult, PersistentTableRows, ProcedureResult, ProcedureStatus, QueryRows, QuerySetId, QuerySetUpdate, ReducerOk, ReducerOutcome, ReducerResult, RowSizeHint, ServerMessage, SingleTableRows, Subscribe, SubscribeApplied, SubscribeBatch, SubscribeBatchApplied, SubscribeSet, SubscribeSetOutcome, SubscribeSetResult, SubscriptionError, TableUpdate, TableUpdateRows, TransactionUpdate, Unsubscribe, UnsubscribeApplied, UnsubscribeFlags, LogLevelIdentifierIcon, LogStyle, LogTextStyle, LogLevelRank, globalLogLevel, shouldLog, resolveLazy, toHex, ARRAY_TRUNCATION_THRESHOLD, ARRAY_PREVIEW_COUNT, SENSITIVE_KEYS, stringify2, stdbLogger, _events, _a8, EventEmitter, scalarCompare, isRange, inRange, newIndexNode, _indexes, _TableCacheImpl_instances, makeReadonlyIndex_fn, setRow_fn, deleteRow_fn, _a9, TableCacheImpl, TableMap, ClientCache, SemanticVersion, _MINIMUM_CLI_VERSION, WebSocketTokenError, _ws, __WebsocketDecompressAdapter_instances, decompress_fn, _a10, WebsocketDecompressAdapter, _uri, _nameOrAddress, _identity, _token, _emitter, _compression, _lightMode, _confirmedReads, _automaticReconnect, _reconnectPolicy, _tokenProvider, _createWSFn, _a11, DbConnectionBuilder, INTERNAL_REMOTE_MODULE, _onApplied, _onError, _a12, SubscriptionBuilderImpl, SubscriptionManager, _querySetId, _unsubscribeCalled, _endedState, _activeState, _emitter2, _a13, SubscriptionHandleImpl, V2_WS_PROTOCOL, V3_WS_PROTOCOL, PREFERRED_WS_PROTOCOLS, EMPTY_V3_PAYLOAD_ERR, RECONNECT_INITIAL_DELAY_MS, RECONNECT_MAX_DELAY_MS, RECONNECT_JITTER, RECONNECT_MIN_DELAY_FLOOR_MS, RECONNECT_MAX_DELAY_FLOOR_MS, DEFAULT_RECONNECT_POLICY, TOKEN_REFRESH_MARGIN_FRACTION, TOKEN_REFRESH_MIN_MARGIN_MS, WebSocketProtocolError, SESSION_BUSY_CLOSE_CODE, TEXT_ENCODER, CLIENT_MESSAGE_CALL_REDUCER_TAG, CLIENT_MESSAGE_CALL_PROCEDURE_TAG, MAX_V3_OUTBOUND_FRAME_BYTES, WS_READY_STATE_CLOSING, WS_READY_STATE_CLOSED, _connectionError, _connectionIdHex, _sessionIdHex, _automaticReconnect2, _reconnectPolicy2, _tokenProvider2, _wsBaseUrl, _nameOrAddress2, _createWSFn2, _compression2, _lightMode2, _confirmedReads2, _socketGeneration, _hasEverConnected, _connectionEnded, _reconnectAttempt, _reconnectTimer, _forceTokenRefresh, _usedFreshToken, _livenessCleanup, _pendingReplay, _preparingReplay, _socketEstablished, _queryId, _requestId, _eventId, _emitter3, _inboundQueue, _inboundQueueOffset, _isDrainingInboundQueue, _outboundQueue, _isOutboundFlushScheduled, _negotiatedWsProtocol, _subscriptionManager, _remoteModule, _reducerCallbacks, _reducerCallInfo, _procedureCallbacks, _pendingCallRejecters, _rowDeserializers, _rowIdMetadata, _reducerArgsSerializers, _procedureSerializers, _reducerNameBytes, _procedureNameBytes, _sourceNameToTableDef, _messageReader, _rowListReader, _clientFrameEncoder, _boundSubscriptionBuilder, _boundDisconnect, _DbConnectionImpl2_instances, openSocket_fn, tokenForAttempt_fn, handleConnectionLoss_fn, handleAttemptFailure_fn, reconnectDelayMs_fn, scheduleReconnect_fn, clearReconnectTimer_fn, endConnection_fn, failInFlightCalls_fn, discardSocket_fn, installLivenessListeners_fn, removeLivenessListeners_fn, handleLivenessResume_fn, _getNextQueryId, _getNextRequestId, makeDbView_fn, makeReducers_fn, makeProcedures_fn, makeEventContext_fn, sendSubscription_fn, replaySubscriptions_fn, applyReplayBatch_fn, endSubscription_fn, parseRowList_fn, mergeTableUpdates_fn, queryRowsToTableUpdates_fn, tableUpdateRowsToOperations_fn, querySetUpdateToTableUpdates_fn, flushOutboundQueue_fn, flushOutboundQueueV2_fn, flushOutboundQueueV3_fn, scheduleOutboundFlush_fn, scheduleDeferredOutboundFlush_fn, scheduleOutboundFlushWith_fn, _reducerArgsEncoder, _clientMessageEncoder, sendEncodedMessage_fn, rejectCallIfDisconnected_fn, sendMessage_fn, sendCallReducerMessage_fn, sendCallProcedureMessage_fn, setConnectionId_fn, nextEventId_fn, handleOnOpen_fn, applyTableUpdates_fn, applyTransactionUpdates_fn, dispatchPendingCallbacks_fn, processServerMessage_fn, processV2Message_fn, processMessage_fn, handleProtocolError_fn, handleOnMessage_fn, callReducerWithEncodedName_fn, callReducerGeneric_fn, callProcedureWithEncodedName_fn, callProcedureGeneric_fn, _a14, DbConnectionImpl2, _compoundTypes, _moduleDef, _ModuleContext_instances, registerCompoundTypeRecursively_fn, _a15, ModuleContext, Tables, receiverModules, identityModules, AlgebraicType2, CaseConversionPolicy, ExplicitNameEntry, ExplicitNames, FunctionVisibility, HttpHeaderPair, HttpHeaders, HttpMethod, HttpVersion, IndexType, Lifecycle, MethodOrAny, MiscModuleExport, NameMapping, ProductType2, ProductTypeElement, RawColumnDefV8, RawColumnDefaultValueV10, RawColumnDefaultValueV9, RawConstraintDataV9, RawConstraintDefV10, RawConstraintDefV8, RawConstraintDefV9, RawEnvVarTypeV10, RawEnvironmentDeclarationV10, RawHttpHandlerDefV10, RawHttpRouteDefV10, RawIndexAlgorithm, RawIndexDefV10, RawIndexDefV8, RawIndexDefV9, RawLifeCycleReducerDefV10, RawMiscModuleExportV9, RawModuleDefV10, RawModuleDefV10Section, RawModuleDefV8, RawModuleDefV9, RawOutboxDefV10, RawProcedureDefV10, RawProcedureDefV9, RawReducerDefV10, RawReducerDefV9, RawRowLevelSecurityDefV9, RawScheduleDefV10, RawScheduleDefV9, RawScopedTypeNameV10, RawScopedTypeNameV9, RawSequenceDefV10, RawSequenceDefV8, RawSequenceDefV9, RawSubmoduleV10, RawTableCachePolicyV10, RawTableDefV10, RawTableDefV8, RawTableDefV9, RawTypeDefV10, RawTypeDefV9, RawUniqueConstraintDataV9, RawViewDefV10, RawViewDefV9, RawViewPrimaryKeyDefV10, ReducerDef, SumType2, SumTypeVariant, TableAccess, TableCachePolicy, TableDesc, TableType, TypeAlias, Typespace, Reducers;
  var init_index_browser = __esm({
    "../../samples/Game3D/WorldStreamBrowserBridge/node_modules/spacetimedb/dist/index.browser.mjs"() {
      import_base64_js = __toESM(require_base64_js(), 1);
      init_wrapper();
      textDecoder = new TextDecoder("utf-8");
      BinaryReader = (_a = class {
        constructor(input) {
          __privateAdd(this, _BinaryReader_instances);
          /**
           * The DataView used to read values from the binary data.
           *
           * Note: The DataView's `byteOffset` is relative to the beginning of the
           * underlying ArrayBuffer, not the start of the provided Uint8Array input.
           * This `BinaryReader`'s `#offset` field is used to track the current read position
           * relative to the start of the provided Uint8Array input.
           */
          __publicField(this, "view");
          /**
           * Represents the offset (in bytes) relative to the start of the DataView
           * and provided Uint8Array input.
           *
           * Note: This is *not* the absolute byte offset within the underlying ArrayBuffer.
           */
          __publicField(this, "offset", 0);
          this.view = input instanceof DataView ? input : new DataView(input.buffer, input.byteOffset, input.byteLength);
          this.offset = 0;
        }
        reset(input) {
          this.view = input instanceof DataView ? input : new DataView(input.buffer, input.byteOffset, input.byteLength);
          this.offset = 0;
        }
        get remaining() {
          return this.view.byteLength - this.offset;
        }
        readUInt8Array() {
          const length = this.readU32();
          __privateMethod(this, _BinaryReader_instances, ensure_fn).call(this, length);
          return this.readBytes(length).slice();
        }
        readBool() {
          const value = this.view.getUint8(this.offset);
          this.offset += 1;
          return value !== 0;
        }
        readByte() {
          const value = this.view.getUint8(this.offset);
          this.offset += 1;
          return value;
        }
        readBytes(length) {
          const array = new Uint8Array(
            this.view.buffer,
            this.view.byteOffset + this.offset,
            length
          );
          this.offset += length;
          return array;
        }
        readI8() {
          const value = this.view.getInt8(this.offset);
          this.offset += 1;
          return value;
        }
        readU8() {
          return this.readByte();
        }
        readI16() {
          const value = this.view.getInt16(this.offset, true);
          this.offset += 2;
          return value;
        }
        readU16() {
          const value = this.view.getUint16(this.offset, true);
          this.offset += 2;
          return value;
        }
        readI32() {
          const value = this.view.getInt32(this.offset, true);
          this.offset += 4;
          return value;
        }
        readU32() {
          const value = this.view.getUint32(this.offset, true);
          this.offset += 4;
          return value;
        }
        readI64() {
          const value = this.view.getBigInt64(this.offset, true);
          this.offset += 8;
          return value;
        }
        readU64() {
          const value = this.view.getBigUint64(this.offset, true);
          this.offset += 8;
          return value;
        }
        readU128() {
          const lowerPart = this.view.getBigUint64(this.offset, true);
          const upperPart = this.view.getBigUint64(this.offset + 8, true);
          this.offset += 16;
          return (upperPart << BigInt(64)) + lowerPart;
        }
        readI128() {
          const lowerPart = this.view.getBigUint64(this.offset, true);
          const upperPart = this.view.getBigInt64(this.offset + 8, true);
          this.offset += 16;
          return (upperPart << BigInt(64)) + lowerPart;
        }
        readU256() {
          const p0 = this.view.getBigUint64(this.offset, true);
          const p1 = this.view.getBigUint64(this.offset + 8, true);
          const p2 = this.view.getBigUint64(this.offset + 16, true);
          const p3 = this.view.getBigUint64(this.offset + 24, true);
          this.offset += 32;
          return (p3 << BigInt(3 * 64)) + (p2 << BigInt(2 * 64)) + (p1 << BigInt(1 * 64)) + p0;
        }
        readI256() {
          const p0 = this.view.getBigUint64(this.offset, true);
          const p1 = this.view.getBigUint64(this.offset + 8, true);
          const p2 = this.view.getBigUint64(this.offset + 16, true);
          const p3 = this.view.getBigInt64(this.offset + 24, true);
          this.offset += 32;
          return (p3 << BigInt(3 * 64)) + (p2 << BigInt(2 * 64)) + (p1 << BigInt(1 * 64)) + p0;
        }
        readF32() {
          const value = this.view.getFloat32(this.offset, true);
          this.offset += 4;
          return value;
        }
        readF64() {
          const value = this.view.getFloat64(this.offset, true);
          this.offset += 8;
          return value;
        }
        readString() {
          const length = this.readU32();
          __privateMethod(this, _BinaryReader_instances, ensure_fn).call(this, length);
          const bytes = this.readBytes(length);
          return textDecoder.decode(bytes);
        }
      }, _BinaryReader_instances = new WeakSet(), /** Ensure we have at least `n` bytes left to read */
      ensure_fn = function(n) {
        if (this.offset + n > this.view.byteLength) {
          throw new RangeError(
            `Tried to read ${n} byte(s) at relative offset ${this.offset}, but only ${this.remaining} byte(s) remain`
          );
        }
      }, _a);
      textEncoder = new TextEncoder();
      ArrayBufferPrototypeTransfer = ArrayBuffer.prototype.transfer ?? function(newByteLength) {
        if (newByteLength === void 0) {
          return this.slice();
        } else if (newByteLength <= this.byteLength) {
          return this.slice(0, newByteLength);
        } else {
          const copy = new Uint8Array(newByteLength);
          copy.set(new Uint8Array(this));
          return copy.buffer;
        }
      };
      ResizableBuffer = class {
        constructor(init) {
          __publicField(this, "buffer");
          __publicField(this, "view");
          this.buffer = typeof init === "number" ? new ArrayBuffer(init) : init;
          this.view = new DataView(this.buffer);
        }
        get capacity() {
          return this.buffer.byteLength;
        }
        grow(newSize) {
          if (newSize <= this.buffer.byteLength) return;
          this.buffer = ArrayBufferPrototypeTransfer.call(this.buffer, newSize);
          this.view = new DataView(this.buffer);
        }
      };
      BinaryWriter = class {
        constructor(init) {
          __publicField(this, "buffer");
          __publicField(this, "offset", 0);
          this.buffer = typeof init === "number" ? new ResizableBuffer(init) : init;
        }
        clear() {
          this.offset = 0;
        }
        reset(buffer) {
          this.buffer = buffer;
          this.offset = 0;
        }
        expandBuffer(additionalCapacity) {
          const minCapacity = this.offset + additionalCapacity + 1;
          if (minCapacity <= this.buffer.capacity) return;
          let newCapacity = this.buffer.capacity * 2;
          if (newCapacity < minCapacity) newCapacity = minCapacity;
          this.buffer.grow(newCapacity);
        }
        toBase64() {
          return (0, import_base64_js.fromByteArray)(this.getBuffer());
        }
        getBuffer() {
          return new Uint8Array(this.buffer.buffer, 0, this.offset);
        }
        get view() {
          return this.buffer.view;
        }
        writeUInt8Array(value) {
          const length = value.length;
          this.expandBuffer(4 + length);
          this.writeU32(length);
          new Uint8Array(this.buffer.buffer, this.offset).set(value);
          this.offset += length;
        }
        writeBool(value) {
          this.expandBuffer(1);
          this.view.setUint8(this.offset, value ? 1 : 0);
          this.offset += 1;
        }
        writeByte(value) {
          this.expandBuffer(1);
          this.view.setUint8(this.offset, value);
          this.offset += 1;
        }
        writeBytes(value) {
          this.expandBuffer(value.length);
          new Uint8Array(this.buffer.buffer, this.offset, value.length).set(value);
          this.offset += value.length;
        }
        writeI8(value) {
          this.expandBuffer(1);
          this.view.setInt8(this.offset, value);
          this.offset += 1;
        }
        writeU8(value) {
          this.expandBuffer(1);
          this.view.setUint8(this.offset, value);
          this.offset += 1;
        }
        writeI16(value) {
          this.expandBuffer(2);
          this.view.setInt16(this.offset, value, true);
          this.offset += 2;
        }
        writeU16(value) {
          this.expandBuffer(2);
          this.view.setUint16(this.offset, value, true);
          this.offset += 2;
        }
        writeI32(value) {
          this.expandBuffer(4);
          this.view.setInt32(this.offset, value, true);
          this.offset += 4;
        }
        writeU32(value) {
          this.expandBuffer(4);
          this.view.setUint32(this.offset, value, true);
          this.offset += 4;
        }
        writeI64(value) {
          this.expandBuffer(8);
          this.view.setBigInt64(this.offset, value, true);
          this.offset += 8;
        }
        writeU64(value) {
          this.expandBuffer(8);
          this.view.setBigUint64(this.offset, value, true);
          this.offset += 8;
        }
        writeU128(value) {
          this.expandBuffer(16);
          const lowerPart = value & BigInt("0xFFFFFFFFFFFFFFFF");
          const upperPart = value >> BigInt(64);
          this.view.setBigUint64(this.offset, lowerPart, true);
          this.view.setBigUint64(this.offset + 8, upperPart, true);
          this.offset += 16;
        }
        writeI128(value) {
          this.expandBuffer(16);
          const lowerPart = value & BigInt("0xFFFFFFFFFFFFFFFF");
          const upperPart = value >> BigInt(64);
          this.view.setBigInt64(this.offset, lowerPart, true);
          this.view.setBigInt64(this.offset + 8, upperPart, true);
          this.offset += 16;
        }
        writeU256(value) {
          this.expandBuffer(32);
          const low_64_mask = BigInt("0xFFFFFFFFFFFFFFFF");
          const p0 = value & low_64_mask;
          const p1 = value >> BigInt(64 * 1) & low_64_mask;
          const p2 = value >> BigInt(64 * 2) & low_64_mask;
          const p3 = value >> BigInt(64 * 3);
          this.view.setBigUint64(this.offset + 8 * 0, p0, true);
          this.view.setBigUint64(this.offset + 8 * 1, p1, true);
          this.view.setBigUint64(this.offset + 8 * 2, p2, true);
          this.view.setBigUint64(this.offset + 8 * 3, p3, true);
          this.offset += 32;
        }
        writeI256(value) {
          this.expandBuffer(32);
          const low_64_mask = BigInt("0xFFFFFFFFFFFFFFFF");
          const p0 = value & low_64_mask;
          const p1 = value >> BigInt(64 * 1) & low_64_mask;
          const p2 = value >> BigInt(64 * 2) & low_64_mask;
          const p3 = value >> BigInt(64 * 3);
          this.view.setBigUint64(this.offset + 8 * 0, p0, true);
          this.view.setBigUint64(this.offset + 8 * 1, p1, true);
          this.view.setBigUint64(this.offset + 8 * 2, p2, true);
          this.view.setBigInt64(this.offset + 8 * 3, p3, true);
          this.offset += 32;
        }
        writeF32(value) {
          this.expandBuffer(4);
          this.view.setFloat32(this.offset, value, true);
          this.offset += 4;
        }
        writeF64(value) {
          this.expandBuffer(8);
          this.view.setFloat64(this.offset, value, true);
          this.offset += 8;
        }
        writeString(value) {
          const len = value.length;
          this.expandBuffer(4 + len);
          const bytes = new Uint8Array(this.buffer.buffer);
          let offset = this.offset + 4;
          let i = 0;
          for (; i < len; i++) {
            const c = value.charCodeAt(i);
            if (c >= 128) break;
            bytes[offset++] = c;
          }
          if (i === len) {
            this.view.setUint32(this.offset, len, true);
            this.offset = offset;
            return;
          }
          this.writeUInt8Array(textEncoder.encode(value));
        }
      };
      hasOwn = Object.hasOwn;
      TimeDuration = (_a2 = class {
        constructor(micros) {
          __publicField(this, "__time_duration_micros__");
          this.__time_duration_micros__ = coerceToBigInt(micros, "TimeDuration");
        }
        /**
         * Get the algebraic type representation of the {@link TimeDuration} type.
         * @returns The algebraic type representation of the type.
         */
        static getAlgebraicType() {
          return AlgebraicType.Product({
            elements: [
              {
                name: "__time_duration_micros__",
                algebraicType: AlgebraicType.I64
              }
            ]
          });
        }
        static isTimeDuration(algebraicType) {
          if (algebraicType.tag !== "Product") {
            return false;
          }
          const elements = algebraicType.value.elements;
          if (elements.length !== 1) {
            return false;
          }
          const microsElement = elements[0];
          return microsElement.name === "__time_duration_micros__" && microsElement.algebraicType.tag === "I64";
        }
        get micros() {
          return this.__time_duration_micros__;
        }
        get millis() {
          return Number(this.micros / _a2.MICROS_PER_MILLIS);
        }
        static fromMillis(millis) {
          return new _a2(BigInt(millis) * _a2.MICROS_PER_MILLIS);
        }
        /** This outputs the same string format that we use in the host and in Rust modules */
        toString() {
          const micros = this.micros;
          const sign = micros < 0 ? "-" : "+";
          const pos = micros < 0 ? -micros : micros;
          const secs = pos / 1000000n;
          const micros_remaining = pos % 1000000n;
          return `${sign}${secs}.${String(micros_remaining).padStart(6, "0")}`;
        }
      }, __publicField(_a2, "MICROS_PER_MILLIS", 1000n), _a2);
      Timestamp = (_a3 = class {
        constructor(micros) {
          __publicField(this, "__timestamp_micros_since_unix_epoch__");
          this.__timestamp_micros_since_unix_epoch__ = coerceToBigInt(
            micros,
            "Timestamp"
          );
        }
        get microsSinceUnixEpoch() {
          return this.__timestamp_micros_since_unix_epoch__;
        }
        /**
         * Get the algebraic type representation of the {@link Timestamp} type.
         * @returns The algebraic type representation of the type.
         */
        static getAlgebraicType() {
          return AlgebraicType.Product({
            elements: [
              {
                name: "__timestamp_micros_since_unix_epoch__",
                algebraicType: AlgebraicType.I64
              }
            ]
          });
        }
        static isTimestamp(algebraicType) {
          if (algebraicType.tag !== "Product") {
            return false;
          }
          const elements = algebraicType.value.elements;
          if (elements.length !== 1) {
            return false;
          }
          const microsElement = elements[0];
          return microsElement.name === "__timestamp_micros_since_unix_epoch__" && microsElement.algebraicType.tag === "I64";
        }
        /**
         * Get a `Timestamp` representing the execution environment's belief of the current moment in time.
         */
        static now() {
          return _a3.fromDate(/* @__PURE__ */ new Date());
        }
        /** Convert to milliseconds since Unix epoch. */
        toMillis() {
          return this.microsSinceUnixEpoch / 1000n;
        }
        /**
         * Get a `Timestamp` representing the same point in time as `date`.
         */
        static fromDate(date) {
          const millis = date.getTime();
          const micros = BigInt(millis) * _a3.MICROS_PER_MILLIS;
          return new _a3(micros);
        }
        /**
         * Get a `Date` representing approximately the same point in time as `this`.
         *
         * This method truncates to millisecond precision,
         * and throws `RangeError` if the `Timestamp` is outside the range representable as a `Date`.
         */
        toDate() {
          const micros = this.__timestamp_micros_since_unix_epoch__;
          const millis = micros / _a3.MICROS_PER_MILLIS;
          if (millis > BigInt(Number.MAX_SAFE_INTEGER) || millis < BigInt(Number.MIN_SAFE_INTEGER)) {
            throw new RangeError(
              "Timestamp is outside of the representable range of JS's Date"
            );
          }
          return new Date(Number(millis));
        }
        /**
         * Get an ISO 8601 / RFC 3339 formatted string representation of this timestamp with microsecond precision.
         *
         * This method preserves the full microsecond precision of the timestamp,
         * and throws `RangeError` if the `Timestamp` is outside the range representable in ISO format.
         *
         * @returns ISO 8601 formatted string with microsecond precision (e.g., '2025-02-17T10:30:45.123456Z')
         */
        toISOString() {
          const micros = this.__timestamp_micros_since_unix_epoch__;
          const millis = micros / _a3.MICROS_PER_MILLIS;
          if (millis > BigInt(Number.MAX_SAFE_INTEGER) || millis < BigInt(Number.MIN_SAFE_INTEGER)) {
            throw new RangeError(
              "Timestamp is outside of the representable range for ISO string formatting"
            );
          }
          const date = new Date(Number(millis));
          const isoBase = date.toISOString();
          const microsRemainder = Math.abs(Number(micros % 1000000n));
          const fractionalPart = String(microsRemainder).padStart(6, "0");
          return isoBase.replace(/\.\d{3}Z$/, `.${fractionalPart}Z`);
        }
        since(other) {
          return new TimeDuration(
            this.__timestamp_micros_since_unix_epoch__ - other.__timestamp_micros_since_unix_epoch__
          );
        }
      }, __publicField(_a3, "MICROS_PER_MILLIS", 1000n), /**
       * The Unix epoch, the midnight at the beginning of January 1, 1970, UTC.
       */
      __publicField(_a3, "UNIX_EPOCH", new _a3(0n)), _a3);
      Uuid = (_a4 = class {
        /**
         * Create a UUID from a raw 128-bit value.
         *
         * @param u - Unsigned 128-bit integer
         * @throws {Error} If the value is outside the valid UUID range
         */
        constructor(u) {
          __publicField(this, "__uuid__");
          const v = coerceToBigInt(u, "Uuid");
          if (v < 0n || v > _a4.MAX_UUID_BIGINT) {
            throw new Error("Invalid UUID: must be between 0 and `MAX_UUID_BIGINT`");
          }
          this.__uuid__ = v;
        }
        /**
         * Create a UUID `v4` from explicit random bytes.
         *
         * This method assumes the bytes are already sufficiently random.
         * It only sets the appropriate bits for the UUID version and variant.
         *
         * @param bytes - Exactly 16 random bytes
         * @returns A UUID `v4`
         * @throws {Error} If `bytes.length !== 16`
         *
         * @example
         * ```ts
         * const randomBytes = new Uint8Array(16);
         * const uuid = Uuid.fromRandomBytesV4(randomBytes);
         *
         * console.assert(
         *   uuid.toString() === "00000000-0000-4000-8000-000000000000"
         * );
         * ```
         */
        static fromRandomBytesV4(bytes) {
          if (bytes.length !== 16) throw new Error("UUID v4 requires 16 bytes");
          const arr = new Uint8Array(bytes);
          arr[6] = arr[6] & 15 | 64;
          arr[8] = arr[8] & 63 | 128;
          return new _a4(_a4.bytesToBigInt(arr));
        }
        /**
         * Generate a UUID `v7` using a monotonic counter from `0` to `2^31 - 1`,
         * a timestamp, and 4 random bytes.
         *
         * The counter wraps around on overflow.
         *
         * The UUID `v7` is structured as follows:
         *
         * ```ascii
         * ┌───────────────────────────────────────────────┬───────────────────┐
         * | B0  | B1  | B2  | B3  | B4  | B5              |         B6        |
         * ├───────────────────────────────────────────────┼───────────────────┤
         * |                 unix_ts_ms                    |      version 7    |
         * └───────────────────────────────────────────────┴───────────────────┘
         * ┌──────────────┬─────────┬──────────────────┬───────────────────────┐
         * | B7           | B8      | B9  | B10 | B11  | B12 | B13 | B14 | B15 |
         * ├──────────────┼─────────┼──────────────────┼───────────────────────┤
         * | counter_high | variant |    counter_low   |        random         |
         * └──────────────┴─────────┴──────────────────┴───────────────────────┘
         * ```
         *
         * @param counter - Mutable monotonic counter (31-bit)
         * @param now - Timestamp since the Unix epoch
         * @param randomBytes - Exactly 4 random bytes
         * @returns A UUID `v7`
         *
         * @throws {Error} If the `counter` is negative
         * @throws {Error} If the `timestamp` is before the Unix epoch
         * @throws {Error} If `randomBytes.length !== 4`
         *
         * @example
         * ```ts
         * const now = Timestamp.fromMillis(1_686_000_000_000n);
         * const counter = { value: 1 };
         * const randomBytes = new Uint8Array(4);
         *
         * const uuid = Uuid.fromCounterV7(counter, now, randomBytes);
         *
         * console.assert(
         *   uuid.toString() === "0000647e-5180-7000-8000-000200000000"
         * );
         * ```
         */
        static fromCounterV7(counter, now, randomBytes) {
          if (randomBytes.length !== 4) {
            throw new Error("`fromCounterV7` requires `randomBytes.length == 4`");
          }
          if (counter.value < 0) {
            throw new Error("`fromCounterV7` uuid `counter` must be non-negative");
          }
          if (now.__timestamp_micros_since_unix_epoch__ < 0) {
            throw new Error("`fromCounterV7` `timestamp` before unix epoch");
          }
          const counterVal = counter.value;
          counter.value = counterVal + 1 & 2147483647;
          const tsMs = now.toMillis() & 0xffffffffffffn;
          const bytes = new Uint8Array(16);
          bytes[0] = Number(tsMs >> 40n & 0xffn);
          bytes[1] = Number(tsMs >> 32n & 0xffn);
          bytes[2] = Number(tsMs >> 24n & 0xffn);
          bytes[3] = Number(tsMs >> 16n & 0xffn);
          bytes[4] = Number(tsMs >> 8n & 0xffn);
          bytes[5] = Number(tsMs & 0xffn);
          bytes[7] = counterVal >>> 23 & 255;
          bytes[9] = counterVal >>> 15 & 255;
          bytes[10] = counterVal >>> 7 & 255;
          bytes[11] = (counterVal & 127) << 1 & 255;
          bytes[12] |= randomBytes[0] & 127;
          bytes[13] = randomBytes[1];
          bytes[14] = randomBytes[2];
          bytes[15] = randomBytes[3];
          bytes[6] = bytes[6] & 15 | 112;
          bytes[8] = bytes[8] & 63 | 128;
          return new _a4(_a4.bytesToBigInt(bytes));
        }
        /**
         * Parse a UUID from a string representation.
         *
         * @param s - UUID string
         * @returns Parsed UUID
         * @throws {Error} If the string is not a valid UUID
         *
         * @example
         * ```ts
         * const s = "01888d6e-5c00-7000-8000-000000000000";
         * const uuid = Uuid.parse(s);
         *
         * console.assert(uuid.toString() === s);
         * ```
         */
        static parse(s) {
          const hex = s.replace(/-/g, "");
          if (hex.length !== 32) throw new Error("Invalid hex UUID");
          let v = 0n;
          for (let i = 0; i < 32; i += 2) {
            v = v << 8n | BigInt(parseInt(hex.slice(i, i + 2), 16));
          }
          return new _a4(v);
        }
        /** Convert to hex string without a 0x prefix. */
        toHexString() {
          return u128ToHexString(this.asBigInt());
        }
        /** Convert to string (hyphenated form). */
        toString() {
          const hex = this.toHexString();
          return hex.slice(0, 8) + "-" + hex.slice(8, 12) + "-" + hex.slice(12, 16) + "-" + hex.slice(16, 20) + "-" + hex.slice(20);
        }
        /** Convert to bigint (u128). */
        asBigInt() {
          return this.__uuid__;
        }
        /** Return a `Uint8Array` of 16 bytes. */
        toBytes() {
          return _a4.bigIntToBytes(this.__uuid__);
        }
        static bytesToBigInt(bytes) {
          let result = 0n;
          for (const b of bytes) result = result << 8n | BigInt(b);
          return result;
        }
        static bigIntToBytes(value) {
          const bytes = new Uint8Array(16);
          for (let i = 15; i >= 0; i--) {
            bytes[i] = Number(value & 0xffn);
            value >>= 8n;
          }
          return bytes;
        }
        /**
         * Returns the version of this UUID.
         *
         * This represents the algorithm used to generate the value.
         *
         * @returns A `UuidVersion`
         * @throws {Error} If the version field is not recognized
         */
        getVersion() {
          const version = this.toBytes()[6] >> 4 & 15;
          switch (version) {
            case 4:
              return "V4";
            case 7:
              return "V7";
            default:
              if (this == _a4.NIL) {
                return "Nil";
              }
              if (this == _a4.MAX) {
                return "Max";
              }
              throw new Error(`Unsupported UUID version: ${version}`);
          }
        }
        /**
         * Extract the monotonic counter from a UUIDv7.
         *
         * Intended for testing and diagnostics.
         * Behavior is undefined if called on a non-V7 UUID.
         *
         * @returns 31-bit counter value
         */
        getCounter() {
          const bytes = this.toBytes();
          const high = bytes[7];
          const mid1 = bytes[9];
          const mid2 = bytes[10];
          const low = bytes[11] >>> 1;
          return high << 23 | mid1 << 15 | mid2 << 7 | low | 0;
        }
        compareTo(other) {
          if (this.__uuid__ < other.__uuid__) return -1;
          if (this.__uuid__ > other.__uuid__) return 1;
          return 0;
        }
        static getAlgebraicType() {
          return AlgebraicType.Product({
            elements: [
              {
                name: "__uuid__",
                algebraicType: AlgebraicType.U128
              }
            ]
          });
        }
      }, /**
       * The nil UUID (all zeros).
       *
       * @example
       * ```ts
       * const uuid = Uuid.NIL;
       * console.assert(
       *   uuid.toString() === "00000000-0000-0000-0000-000000000000"
       * );
       * ```
       */
      __publicField(_a4, "NIL", new _a4(0n)), __publicField(_a4, "MAX_UUID_BIGINT", 0xffffffffffffffffffffffffffffffffn), /**
       * The max UUID (all ones).
       *
       * @example
       * ```ts
       * const uuid = Uuid.MAX;
       * console.assert(
       *   uuid.toString() === "ffffffff-ffff-ffff-ffff-ffffffffffff"
       * );
       * ```
       */
      __publicField(_a4, "MAX", new _a4(_a4.MAX_UUID_BIGINT)), _a4);
      Identity = class _Identity {
        /**
         * Creates a new `Identity`.
         *
         * `data` can be a hexadecimal string or a `bigint`.
         */
        constructor(data) {
          __publicField(this, "__identity__");
          this.__identity__ = typeof data === "string" ? hexStringToU256(data) : coerceToBigInt(data, "Identity");
        }
        /**
         * Get the algebraic type representation of the {@link Identity} type.
         * @returns The algebraic type representation of the type.
         */
        static getAlgebraicType() {
          return AlgebraicType.Product({
            elements: [{ name: "__identity__", algebraicType: AlgebraicType.U256 }]
          });
        }
        /**
         * Check if two identities are equal.
         */
        isEqual(other) {
          return this.toHexString() === other.toHexString();
        }
        /**
         * Check if two identities are equal.
         */
        equals(other) {
          return this.isEqual(other);
        }
        /**
         * Print the identity as a hexadecimal string.
         */
        toHexString() {
          return u256ToHexString(this.__identity__);
        }
        /**
         * Convert the address to a Uint8Array.
         */
        toUint8Array() {
          return u256ToUint8Array(this.__identity__);
        }
        /**
         * Parse an Identity from a hexadecimal string.
         */
        static fromString(str) {
          return new _Identity(str);
        }
        /**
         * Zero identity (0x0000000000000000000000000000000000000000000000000000000000000000)
         */
        static zero() {
          return new _Identity(0n);
        }
        toString() {
          return this.toHexString();
        }
      };
      SERIALIZERS = /* @__PURE__ */ new Map();
      DESERIALIZERS = /* @__PURE__ */ new Map();
      AlgebraicType = {
        Ref: (value) => ({ tag: "Ref", value }),
        Sum: (value) => ({
          tag: "Sum",
          value
        }),
        Product: (value) => ({
          tag: "Product",
          value
        }),
        Array: (value) => ({
          tag: "Array",
          value
        }),
        String: { tag: "String" },
        Bool: { tag: "Bool" },
        I8: { tag: "I8" },
        U8: { tag: "U8" },
        I16: { tag: "I16" },
        U16: { tag: "U16" },
        I32: { tag: "I32" },
        U32: { tag: "U32" },
        I64: { tag: "I64" },
        U64: { tag: "U64" },
        I128: { tag: "I128" },
        U128: { tag: "U128" },
        I256: { tag: "I256" },
        U256: { tag: "U256" },
        F32: { tag: "F32" },
        F64: { tag: "F64" },
        makeSerializer(ty, typespace) {
          if (ty.tag === "Ref") {
            if (!typespace)
              throw new Error("cannot serialize refs without a typespace");
            while (ty.tag === "Ref") ty = typespace.types[ty.value];
          }
          switch (ty.tag) {
            case "Product":
              return ProductType.makeSerializer(ty.value, typespace);
            case "Sum":
              return SumType.makeSerializer(ty.value, typespace);
            case "Array":
              if (ty.value.tag === "U8") {
                return serializeUint8Array;
              } else {
                const serialize = AlgebraicType.makeSerializer(ty.value, typespace);
                return (writer, value) => {
                  writer.writeU32(value.length);
                  for (const elem of value) {
                    serialize(writer, elem);
                  }
                };
              }
            default:
              return primitiveSerializers[ty.tag];
          }
        },
        /** @deprecated Use `makeSerializer` instead. */
        serializeValue(writer, ty, value, typespace) {
          AlgebraicType.makeSerializer(ty, typespace)(writer, value);
        },
        makeDeserializer(ty, typespace) {
          if (ty.tag === "Ref") {
            if (!typespace)
              throw new Error("cannot deserialize refs without a typespace");
            while (ty.tag === "Ref") ty = typespace.types[ty.value];
          }
          switch (ty.tag) {
            case "Product":
              return ProductType.makeDeserializer(ty.value, typespace);
            case "Sum":
              return SumType.makeDeserializer(ty.value, typespace);
            case "Array":
              if (ty.value.tag === "U8") {
                return deserializeUint8Array;
              } else {
                const deserialize = AlgebraicType.makeDeserializer(
                  ty.value,
                  typespace
                );
                return (reader) => {
                  const length = reader.readU32();
                  const result = Array(length);
                  for (let i = 0; i < length; i++) {
                    result[i] = deserialize(reader);
                  }
                  return result;
                };
              }
            default:
              return primitiveDeserializers[ty.tag];
          }
        },
        /** @deprecated Use `makeDeserializer` instead. */
        deserializeValue(reader, ty, typespace) {
          return AlgebraicType.makeDeserializer(ty, typespace)(reader);
        },
        /**
         * Convert a value of the algebraic type into something that can be used as a key in a map.
         * There are no guarantees about being able to order it.
         * This is only guaranteed to be comparable to other values of the same type.
         * @param value A value of the algebraic type
         * @returns Something that can be used as a key in a map.
         */
        intoMapKey: function(ty, value) {
          switch (ty.tag) {
            case "U8":
            case "U16":
            case "U32":
            case "U64":
            case "U128":
            case "U256":
            case "I8":
            case "I16":
            case "I32":
            case "I64":
            case "I128":
            case "I256":
            case "F32":
            case "F64":
            case "String":
            case "Bool":
              return value;
            case "Product":
              return ProductType.intoMapKey(ty.value, value);
            default: {
              const writer = new BinaryWriter(10);
              AlgebraicType.serializeValue(writer, ty, value);
              return writer.toBase64();
            }
          }
        }
      };
      primitiveSerializers = {
        Bool: bindCall(BinaryWriter.prototype.writeBool),
        I8: bindCall(BinaryWriter.prototype.writeI8),
        U8: bindCall(BinaryWriter.prototype.writeU8),
        I16: bindCall(BinaryWriter.prototype.writeI16),
        U16: bindCall(BinaryWriter.prototype.writeU16),
        I32: bindCall(BinaryWriter.prototype.writeI32),
        U32: bindCall(BinaryWriter.prototype.writeU32),
        I64: bindCall(BinaryWriter.prototype.writeI64),
        U64: bindCall(BinaryWriter.prototype.writeU64),
        I128: bindCall(BinaryWriter.prototype.writeI128),
        U128: bindCall(BinaryWriter.prototype.writeU128),
        I256: bindCall(BinaryWriter.prototype.writeI256),
        U256: bindCall(BinaryWriter.prototype.writeU256),
        F32: bindCall(BinaryWriter.prototype.writeF32),
        F64: bindCall(BinaryWriter.prototype.writeF64),
        String: bindCall(BinaryWriter.prototype.writeString)
      };
      Object.freeze(primitiveSerializers);
      serializeUint8Array = bindCall(BinaryWriter.prototype.writeUInt8Array);
      primitiveDeserializers = {
        Bool: bindCall(BinaryReader.prototype.readBool),
        I8: bindCall(BinaryReader.prototype.readI8),
        U8: bindCall(BinaryReader.prototype.readU8),
        I16: bindCall(BinaryReader.prototype.readI16),
        U16: bindCall(BinaryReader.prototype.readU16),
        I32: bindCall(BinaryReader.prototype.readI32),
        U32: bindCall(BinaryReader.prototype.readU32),
        I64: bindCall(BinaryReader.prototype.readI64),
        U64: bindCall(BinaryReader.prototype.readU64),
        I128: bindCall(BinaryReader.prototype.readI128),
        U128: bindCall(BinaryReader.prototype.readU128),
        I256: bindCall(BinaryReader.prototype.readI256),
        U256: bindCall(BinaryReader.prototype.readU256),
        F32: bindCall(BinaryReader.prototype.readF32),
        F64: bindCall(BinaryReader.prototype.readF64),
        String: bindCall(BinaryReader.prototype.readString)
      };
      Object.freeze(primitiveDeserializers);
      deserializeUint8Array = bindCall(BinaryReader.prototype.readUInt8Array);
      primitiveSizes = {
        Bool: 1,
        I8: 1,
        U8: 1,
        I16: 2,
        U16: 2,
        I32: 4,
        U32: 4,
        I64: 8,
        U64: 8,
        I128: 16,
        U128: 16,
        I256: 32,
        U256: 32,
        F32: 4,
        F64: 8
      };
      fixedSizePrimitives = new Set(Object.keys(primitiveSizes));
      isFixedSizeProduct = (ty) => ty.elements.every(
        ({ algebraicType }) => fixedSizePrimitives.has(algebraicType.tag)
      );
      productSize = (ty) => ty.elements.reduce(
        (acc, { algebraicType }) => acc + primitiveSizes[algebraicType.tag],
        0
      );
      primitiveJSName = {
        Bool: "Uint8",
        I8: "Int8",
        U8: "Uint8",
        I16: "Int16",
        U16: "Uint16",
        I32: "Int32",
        U32: "Uint32",
        I64: "BigInt64",
        U64: "BigUint64",
        F32: "Float32",
        F64: "Float64"
      };
      specialProductDeserializers = {
        __time_duration_micros__: (reader) => new TimeDuration(reader.readI64()),
        __timestamp_micros_since_unix_epoch__: (reader) => new Timestamp(reader.readI64()),
        __identity__: (reader) => new Identity(reader.readU256()),
        __connection_id__: (reader) => new ConnectionId(reader.readU128()),
        __uuid__: (reader) => new Uuid(reader.readU128())
      };
      Object.freeze(specialProductDeserializers);
      unitDeserializer = () => ({});
      getElementInitializer = (element) => {
        let init;
        switch (element.algebraicType.tag) {
          case "String":
            init = "''";
            break;
          case "Bool":
            init = "false";
            break;
          case "I8":
          case "U8":
          case "I16":
          case "U16":
          case "I32":
          case "U32":
            init = "0";
            break;
          case "I64":
          case "U64":
          case "I128":
          case "U128":
          case "I256":
          case "U256":
            init = "0n";
            break;
          case "F32":
          case "F64":
            init = "0.0";
            break;
          default:
            init = "undefined";
        }
        return `${element.name}: ${init}`;
      };
      ProductType = {
        makeSerializer(ty, typespace) {
          let serializer = SERIALIZERS.get(ty);
          if (serializer != null) return serializer;
          if (isFixedSizeProduct(ty)) {
            const size = productSize(ty);
            const body2 = `"use strict";
writer.expandBuffer(${size});
const view = writer.view;
${ty.elements.map(
              ({ name, algebraicType: { tag } }) => tag in primitiveJSName ? `view.set${primitiveJSName[tag]}(writer.offset, value.${name}, ${primitiveSizes[tag] > 1 ? "true" : ""});
writer.offset += ${primitiveSizes[tag]};` : `writer.write${tag}(value.${name});`
            ).join("\n")}`;
            serializer = Function("writer", "value", body2);
            SERIALIZERS.set(ty, serializer);
            return serializer;
          }
          const serializers = {};
          const body = '"use strict";\n' + ty.elements.map(
            (element) => `this.${element.name}(writer, value.${element.name});`
          ).join("\n");
          serializer = Function("writer", "value", body).bind(
            serializers
          );
          SERIALIZERS.set(ty, serializer);
          for (const { name, algebraicType } of ty.elements) {
            serializers[name] = AlgebraicType.makeSerializer(
              algebraicType,
              typespace
            );
          }
          Object.freeze(serializers);
          return serializer;
        },
        /** @deprecated Use `makeSerializer` instead. */
        serializeValue(writer, ty, value, typespace) {
          ProductType.makeSerializer(ty, typespace)(writer, value);
        },
        makeDeserializer(ty, typespace) {
          switch (ty.elements.length) {
            case 0:
              return unitDeserializer;
            case 1: {
              const fieldName = ty.elements[0].name;
              if (hasOwn(specialProductDeserializers, fieldName))
                return specialProductDeserializers[fieldName];
            }
          }
          let deserializer = DESERIALIZERS.get(ty);
          if (deserializer != null) return deserializer;
          if (isFixedSizeProduct(ty)) {
            const body = `"use strict";
const result = { ${ty.elements.map(getElementInitializer).join(", ")} };
const view = reader.view;
${ty.elements.map(
              ({ name, algebraicType: { tag } }) => tag in primitiveJSName ? tag === "Bool" ? `result.${name} = view.getUint8(reader.offset) !== 0;
reader.offset += 1;` : `result.${name} = view.get${primitiveJSName[tag]}(reader.offset, ${primitiveSizes[tag] > 1 ? "true" : ""});
reader.offset += ${primitiveSizes[tag]};` : `result.${name} = reader.read${tag}();`
            ).join("\n")}
return result;`;
            deserializer = Function("reader", body);
            DESERIALIZERS.set(ty, deserializer);
            return deserializer;
          }
          const deserializers = {};
          deserializer = Function(
            "reader",
            `"use strict";
const result = { ${ty.elements.map(getElementInitializer).join(", ")} };
${ty.elements.map(({ name }) => `result.${name} = this.${name}(reader);`).join("\n")}
return result;`
          ).bind(deserializers);
          DESERIALIZERS.set(ty, deserializer);
          for (const { name, algebraicType } of ty.elements) {
            deserializers[name] = AlgebraicType.makeDeserializer(
              algebraicType,
              typespace
            );
          }
          Object.freeze(deserializers);
          return deserializer;
        },
        /** @deprecated Use `makeDeserializer` instead. */
        deserializeValue(reader, ty, typespace) {
          return ProductType.makeDeserializer(ty, typespace)(reader);
        },
        intoMapKey(ty, value) {
          if (ty.elements.length === 1) {
            const fieldName = ty.elements[0].name;
            if (hasOwn(specialProductDeserializers, fieldName)) {
              return value[fieldName];
            }
          }
          const writer = new BinaryWriter(10);
          AlgebraicType.serializeValue(writer, AlgebraicType.Product(ty), value);
          return writer.toBase64();
        }
      };
      SumType = {
        makeSerializer(ty, typespace) {
          if (ty.variants.length == 2 && ty.variants[0].name === "some" && ty.variants[1].name === "none") {
            const serialize = AlgebraicType.makeSerializer(
              ty.variants[0].algebraicType,
              typespace
            );
            return (writer, value) => {
              if (value !== null && value !== void 0) {
                writer.writeByte(0);
                serialize(writer, value);
              } else {
                writer.writeByte(1);
              }
            };
          } else if (ty.variants.length == 2 && ty.variants[0].name === "ok" && ty.variants[1].name === "err") {
            const serializeOk = AlgebraicType.makeSerializer(
              ty.variants[0].algebraicType,
              typespace
            );
            const serializeErr = AlgebraicType.makeSerializer(
              ty.variants[1].algebraicType,
              typespace
            );
            return (writer, value) => {
              if ("ok" in value) {
                writer.writeU8(0);
                serializeOk(writer, value.ok);
              } else if ("err" in value) {
                writer.writeU8(1);
                serializeErr(writer, value.err);
              } else {
                throw new TypeError(
                  "could not serialize result: object had neither a `ok` nor an `err` field"
                );
              }
            };
          } else {
            let serializer = SERIALIZERS.get(ty);
            if (serializer != null) return serializer;
            const serializers = {};
            const body = `switch (value.tag) {
${ty.variants.map(
              ({ name }, i) => `  case ${JSON.stringify(name)}:
    writer.writeByte(${i});
    return this.${name}(writer, value.value);`
            ).join("\n")}
  default:
    throw new TypeError(
      \`Could not serialize sum type; unknown tag \${value.tag}\`
    )
}
`;
            serializer = Function("writer", "value", body).bind(
              serializers
            );
            SERIALIZERS.set(ty, serializer);
            for (const { name, algebraicType } of ty.variants) {
              serializers[name] = AlgebraicType.makeSerializer(
                algebraicType,
                typespace
              );
            }
            Object.freeze(serializers);
            return serializer;
          }
        },
        /** @deprecated Use `makeSerializer` instead. */
        serializeValue(writer, ty, value, typespace) {
          SumType.makeSerializer(ty, typespace)(writer, value);
        },
        makeDeserializer(ty, typespace) {
          if (ty.variants.length == 2 && ty.variants[0].name === "some" && ty.variants[1].name === "none") {
            const deserialize = AlgebraicType.makeDeserializer(
              ty.variants[0].algebraicType,
              typespace
            );
            return (reader) => {
              const tag = reader.readU8();
              if (tag === 0) {
                return deserialize(reader);
              } else if (tag === 1) {
                return void 0;
              } else {
                throw `Can't deserialize an option type, couldn't find ${tag} tag`;
              }
            };
          } else if (ty.variants.length == 2 && ty.variants[0].name === "ok" && ty.variants[1].name === "err") {
            const deserializeOk = AlgebraicType.makeDeserializer(
              ty.variants[0].algebraicType,
              typespace
            );
            const deserializeErr = AlgebraicType.makeDeserializer(
              ty.variants[1].algebraicType,
              typespace
            );
            return (reader) => {
              const tag = reader.readByte();
              if (tag === 0) {
                return { ok: deserializeOk(reader) };
              } else if (tag === 1) {
                return { err: deserializeErr(reader) };
              } else {
                throw `Can't deserialize a result type, couldn't find ${tag} tag`;
              }
            };
          } else {
            let deserializer = DESERIALIZERS.get(ty);
            if (deserializer != null) return deserializer;
            const deserializers = {};
            deserializer = Function(
              "reader",
              `switch (reader.readU8()) {
${ty.variants.map(
                ({ name }, i) => `case ${i}: return { tag: ${JSON.stringify(name)}, value: this.${name}(reader) };`
              ).join("\n")} }`
            ).bind(deserializers);
            DESERIALIZERS.set(ty, deserializer);
            for (const { name, algebraicType } of ty.variants) {
              deserializers[name] = AlgebraicType.makeDeserializer(
                algebraicType,
                typespace
              );
            }
            Object.freeze(deserializers);
            return deserializer;
          }
        },
        /** @deprecated Use `makeDeserializer` instead. */
        deserializeValue(reader, ty, typespace) {
          return SumType.makeDeserializer(ty, typespace)(reader);
        }
      };
      ConnectionId = class _ConnectionId {
        /**
         * Creates a new `ConnectionId`.
         */
        constructor(data) {
          __publicField(this, "__connection_id__");
          this.__connection_id__ = coerceToBigInt(data, "ConnectionId");
        }
        /**
         * Get the algebraic type representation of the {@link ConnectionId} type.
         * @returns The algebraic type representation of the type.
         */
        static getAlgebraicType() {
          return AlgebraicType.Product({
            elements: [
              { name: "__connection_id__", algebraicType: AlgebraicType.U128 }
            ]
          });
        }
        isZero() {
          return this.__connection_id__ === BigInt(0);
        }
        static nullIfZero(addr) {
          if (addr.isZero()) {
            return null;
          } else {
            return addr;
          }
        }
        static random() {
          function randomU8() {
            return Math.floor(Math.random() * 255);
          }
          let result = BigInt(0);
          for (let i = 0; i < 16; i++) {
            result = result << BigInt(8) | BigInt(randomU8());
          }
          return new _ConnectionId(result);
        }
        /**
         * Compare two connection IDs for equality.
         */
        isEqual(other) {
          return this.__connection_id__ == other.__connection_id__;
        }
        /**
         * Check if two connection IDs are equal.
         */
        equals(other) {
          return this.isEqual(other);
        }
        /**
         * Print the connection ID as a hexadecimal string.
         */
        toHexString() {
          return u128ToHexString(this.__connection_id__);
        }
        /**
         * Convert the connection ID to a Uint8Array.
         */
        toUint8Array() {
          return u128ToUint8Array(this.__connection_id__);
        }
        /**
         * Parse a connection ID from a hexadecimal string.
         */
        static fromString(str) {
          return new _ConnectionId(hexStringToU128(str));
        }
        static fromStringOrNull(str) {
          const addr = _ConnectionId.fromString(str);
          if (addr.isZero()) {
            return null;
          } else {
            return addr;
          }
        }
      };
      SenderError = class extends Error {
        constructor(message) {
          super(message);
        }
        get name() {
          return "SenderError";
        }
      };
      InternalError = class extends Error {
        constructor(message) {
          super(message);
        }
        get name() {
          return "InternalError";
        }
      };
      DisconnectedError = class extends Error {
        constructor(message = "Not connected to SpacetimeDB") {
          super(message);
        }
        get name() {
          return "DisconnectedError";
        }
      };
      UnknownCallResultError = class extends Error {
        constructor(message = "Connection lost before the call was acknowledged; it may or may not have run") {
          super(message);
        }
        get name() {
          return "UnknownCallResultError";
        }
      };
      IdentityChangedError = class extends Error {
        constructor(message = "Reconnected with a different identity; the token was revoked or replaced") {
          super(message);
        }
        get name() {
          return "IdentityChangedError";
        }
      };
      ScheduleAt = {
        interval(value) {
          return Interval(value);
        },
        time(value) {
          return Time(value);
        },
        getAlgebraicType() {
          return AlgebraicType.Sum({
            variants: [
              {
                name: "Interval",
                algebraicType: TimeDuration.getAlgebraicType()
              },
              { name: "Time", algebraicType: Timestamp.getAlgebraicType() }
            ]
          });
        },
        isScheduleAt(algebraicType) {
          if (algebraicType.tag !== "Sum") {
            return false;
          }
          const variants = algebraicType.value.variants;
          if (variants.length !== 2) {
            return false;
          }
          const intervalVariant = variants.find((v) => v.name === "Interval");
          const timeVariant = variants.find((v) => v.name === "Time");
          if (!intervalVariant || !timeVariant) {
            return false;
          }
          return TimeDuration.isTimeDuration(intervalVariant.algebraicType) && Timestamp.isTimestamp(timeVariant.algebraicType);
        }
      };
      Interval = (micros) => ({
        tag: "Interval",
        value: new TimeDuration(micros)
      });
      Time = (microsSinceUnixEpoch) => ({
        tag: "Time",
        value: new Timestamp(microsSinceUnixEpoch)
      });
      schedule_at_default = ScheduleAt;
      Option = {
        getAlgebraicType(innerType) {
          return AlgebraicType.Sum({
            variants: [
              { name: "some", algebraicType: innerType },
              {
                name: "none",
                algebraicType: AlgebraicType.Product({ elements: [] })
              }
            ]
          });
        }
      };
      Result = {
        getAlgebraicType(okType, errType) {
          return AlgebraicType.Sum({
            variants: [
              { name: "ok", algebraicType: okType },
              { name: "err", algebraicType: errType }
            ]
          });
        }
      };
      QueryBrand = /* @__PURE__ */ Symbol("QueryBrand");
      isRowTypedQuery = (val) => !!val && typeof val === "object" && QueryBrand in val;
      SemijoinImpl = (_a5 = QueryBrand, _b = class {
        constructor(sourceQuery, filterQuery, joinCondition) {
          __publicField(this, _a5, true);
          __publicField(this, "type", "semijoin");
          this.sourceQuery = sourceQuery;
          this.filterQuery = filterQuery;
          this.joinCondition = joinCondition;
          if (sourceQuery.table.sourceName === filterQuery.table.sourceName) {
            throw new Error("Cannot semijoin a table to itself");
          }
        }
        build() {
          return this;
        }
        where(predicate) {
          const nextSourceQuery = this.sourceQuery.where(predicate);
          return new _b(
            nextSourceQuery,
            this.filterQuery,
            this.joinCondition
          );
        }
        toSql() {
          const left = this.filterQuery;
          const right = this.sourceQuery;
          const leftTable = quoteIdentifier(left.table.sourceName);
          const rightTable = quoteIdentifier(right.table.sourceName);
          let sql = `SELECT ${rightTable}.* FROM ${leftTable} JOIN ${rightTable} ON ${booleanExprToSql(this.joinCondition)}`;
          const clauses = [];
          if (left.whereClause) {
            clauses.push(booleanExprToSql(left.whereClause));
          }
          if (right.whereClause) {
            clauses.push(booleanExprToSql(right.whereClause));
          }
          if (clauses.length > 0) {
            const whereSql = clauses.length === 1 ? clauses[0] : clauses.map(wrapInParens).join(" AND ");
            sql += ` WHERE ${whereSql}`;
          }
          return sql;
        }
      }, _b);
      FromBuilder = (_a6 = QueryBrand, _b2 = class {
        constructor(table2, whereClause) {
          __publicField(this, _a6, true);
          this.table = table2;
          this.whereClause = whereClause;
        }
        where(predicate) {
          const newCondition = normalizePredicateExpr(predicate(this.table.cols));
          const nextWhere = this.whereClause ? this.whereClause.and(newCondition) : newCondition;
          return new _b2(this.table, nextWhere);
        }
        rightSemijoin(right, on) {
          const sourceQuery = new _b2(right);
          const joinCondition = on(
            this.table.indexedCols,
            right.indexedCols
          );
          return new SemijoinImpl(sourceQuery, this, joinCondition);
        }
        leftSemijoin(right, on) {
          const filterQuery = new _b2(right);
          const joinCondition = on(
            this.table.indexedCols,
            right.indexedCols
          );
          return new SemijoinImpl(this, filterQuery, joinCondition);
        }
        toSql() {
          return renderSelectSqlWithJoins(this.table, this.whereClause);
        }
        build() {
          return this;
        }
      }, _b2);
      TableRefImpl = (_a7 = QueryBrand, class {
        constructor(tableDef) {
          __publicField(this, _a7, true);
          __publicField(this, "type", "table");
          __publicField(this, "sourceName");
          __publicField(this, "accessorName");
          __publicField(this, "cols");
          __publicField(this, "indexedCols");
          __publicField(this, "tableDef");
          this.sourceName = tableDef.sourceName;
          this.accessorName = tableDef.accessorName;
          this.cols = createRowExpr(tableDef);
          this.indexedCols = this.cols;
          this.tableDef = tableDef;
          Object.freeze(this);
        }
        // Delegate UntypedTableDef properties from tableDef so this can be used as a table def.
        get columns() {
          return this.tableDef.columns;
        }
        get indexes() {
          return this.tableDef.indexes;
        }
        get rowType() {
          return this.tableDef.rowType;
        }
        get constraints() {
          return this.tableDef.constraints;
        }
        asFrom() {
          return new FromBuilder(this);
        }
        rightSemijoin(other, on) {
          return this.asFrom().rightSemijoin(other, on);
        }
        leftSemijoin(other, on) {
          return this.asFrom().leftSemijoin(other, on);
        }
        build() {
          return this.asFrom().build();
        }
        toSql() {
          return this.asFrom().toSql();
        }
        where(predicate) {
          return this.asFrom().where(predicate);
        }
      });
      ColumnExpression = class {
        constructor(table2, column, spacetimeType, columnName) {
          __publicField(this, "type", "column");
          // This is the column accessor
          __publicField(this, "column");
          // The name of the column in the database.
          __publicField(this, "columnName");
          __publicField(this, "table");
          // phantom: actual runtime value is undefined
          __publicField(this, "tsValueType");
          __publicField(this, "spacetimeType");
          this.table = table2;
          this.column = column;
          this.columnName = columnName || column;
          this.spacetimeType = spacetimeType;
        }
        eq(x) {
          return new BooleanExpr({
            type: "eq",
            left: this,
            right: normalizeValue(x)
          });
        }
        ne(x) {
          return new BooleanExpr({
            type: "ne",
            left: this,
            right: normalizeValue(x)
          });
        }
        lt(x) {
          return new BooleanExpr({
            type: "lt",
            left: this,
            right: normalizeValue(x)
          });
        }
        lte(x) {
          return new BooleanExpr({
            type: "lte",
            left: this,
            right: normalizeValue(x)
          });
        }
        gt(x) {
          return new BooleanExpr({
            type: "gt",
            left: this,
            right: normalizeValue(x)
          });
        }
        gte(x) {
          return new BooleanExpr({
            type: "gte",
            left: this,
            right: normalizeValue(x)
          });
        }
      };
      BooleanExpr = class _BooleanExpr {
        constructor(data) {
          this.data = data;
        }
        and(other) {
          return new _BooleanExpr({
            type: "and",
            clauses: [this.data, other.data]
          });
        }
        or(other) {
          return new _BooleanExpr({
            type: "or",
            clauses: [this.data, other.data]
          });
        }
        not() {
          return new _BooleanExpr({ type: "not", clause: this.data });
        }
      };
      TypeBuilder = class {
        constructor(algebraicType) {
          /**
           * The TypeScript phantom type. This is not stored at runtime,
           * but is visible to the compiler
           */
          __publicField(this, "type");
          /**
           * The SpacetimeDB algebraic type (run‑time value). In addition to storing
           * the runtime representation of the `AlgebraicType`, it also captures
           * the TypeScript type information of the `AlgebraicType`. That is to say
           * the value is not merely an `AlgebraicType`, but is constructed to be
           * the corresponding concrete `AlgebraicType` for the TypeScript type `Type`.
           *
           * e.g. `string` corresponds to `AlgebraicType.String`
           */
          __publicField(this, "algebraicType");
          this.algebraicType = algebraicType;
        }
        optional() {
          return new OptionBuilder(this);
        }
        /** Match this column to a receiver parameter in an outbox table. */
        param(opts) {
          return new ColumnBuilder(this, { paramName: opts.name });
        }
        serialize(writer, value) {
          const serialize = this.serialize = AlgebraicType.makeSerializer(
            this.algebraicType
          );
          serialize(writer, value);
        }
        deserialize(reader) {
          const deserialize = this.deserialize = AlgebraicType.makeDeserializer(
            this.algebraicType
          );
          return deserialize(reader);
        }
      };
      U8Builder = class extends TypeBuilder {
        constructor() {
          super(AlgebraicType.U8);
        }
        index(algorithm = "btree") {
          return new U8ColumnBuilder(
            this,
            set(defaultMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new U8ColumnBuilder(this, set(defaultMetadata, { isUnique: true }));
        }
        primaryKey() {
          return new U8ColumnBuilder(
            this,
            set(defaultMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new U8ColumnBuilder(
            this,
            set(defaultMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new U8ColumnBuilder(
            this,
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new U8ColumnBuilder(this, set(defaultMetadata, { name }));
        }
      };
      U16Builder = class extends TypeBuilder {
        constructor() {
          super(AlgebraicType.U16);
        }
        index(algorithm = "btree") {
          return new U16ColumnBuilder(
            this,
            set(defaultMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new U16ColumnBuilder(this, set(defaultMetadata, { isUnique: true }));
        }
        primaryKey() {
          return new U16ColumnBuilder(
            this,
            set(defaultMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new U16ColumnBuilder(
            this,
            set(defaultMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new U16ColumnBuilder(
            this,
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new U16ColumnBuilder(this, set(defaultMetadata, { name }));
        }
      };
      U32Builder = class extends TypeBuilder {
        constructor() {
          super(AlgebraicType.U32);
        }
        index(algorithm = "btree") {
          return new U32ColumnBuilder(
            this,
            set(defaultMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new U32ColumnBuilder(this, set(defaultMetadata, { isUnique: true }));
        }
        primaryKey() {
          return new U32ColumnBuilder(
            this,
            set(defaultMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new U32ColumnBuilder(
            this,
            set(defaultMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new U32ColumnBuilder(
            this,
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new U32ColumnBuilder(this, set(defaultMetadata, { name }));
        }
      };
      U64Builder = class extends TypeBuilder {
        constructor() {
          super(AlgebraicType.U64);
        }
        index(algorithm = "btree") {
          return new U64ColumnBuilder(
            this,
            set(defaultMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new U64ColumnBuilder(this, set(defaultMetadata, { isUnique: true }));
        }
        primaryKey() {
          return new U64ColumnBuilder(
            this,
            set(defaultMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new U64ColumnBuilder(
            this,
            set(defaultMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new U64ColumnBuilder(
            this,
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new U64ColumnBuilder(this, set(defaultMetadata, { name }));
        }
      };
      U128Builder = class extends TypeBuilder {
        constructor() {
          super(AlgebraicType.U128);
        }
        index(algorithm = "btree") {
          return new U128ColumnBuilder(
            this,
            set(defaultMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new U128ColumnBuilder(
            this,
            set(defaultMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new U128ColumnBuilder(
            this,
            set(defaultMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new U128ColumnBuilder(
            this,
            set(defaultMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new U128ColumnBuilder(
            this,
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new U128ColumnBuilder(this, set(defaultMetadata, { name }));
        }
      };
      U256Builder = class extends TypeBuilder {
        constructor() {
          super(AlgebraicType.U256);
        }
        index(algorithm = "btree") {
          return new U256ColumnBuilder(
            this,
            set(defaultMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new U256ColumnBuilder(
            this,
            set(defaultMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new U256ColumnBuilder(
            this,
            set(defaultMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new U256ColumnBuilder(
            this,
            set(defaultMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new U256ColumnBuilder(
            this,
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new U256ColumnBuilder(this, set(defaultMetadata, { name }));
        }
      };
      I8Builder = class extends TypeBuilder {
        constructor() {
          super(AlgebraicType.I8);
        }
        index(algorithm = "btree") {
          return new I8ColumnBuilder(
            this,
            set(defaultMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new I8ColumnBuilder(this, set(defaultMetadata, { isUnique: true }));
        }
        primaryKey() {
          return new I8ColumnBuilder(
            this,
            set(defaultMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new I8ColumnBuilder(
            this,
            set(defaultMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new I8ColumnBuilder(
            this,
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new I8ColumnBuilder(this, set(defaultMetadata, { name }));
        }
      };
      I16Builder = class extends TypeBuilder {
        constructor() {
          super(AlgebraicType.I16);
        }
        index(algorithm = "btree") {
          return new I16ColumnBuilder(
            this,
            set(defaultMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new I16ColumnBuilder(this, set(defaultMetadata, { isUnique: true }));
        }
        primaryKey() {
          return new I16ColumnBuilder(
            this,
            set(defaultMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new I16ColumnBuilder(
            this,
            set(defaultMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new I16ColumnBuilder(
            this,
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new I16ColumnBuilder(this, set(defaultMetadata, { name }));
        }
      };
      I32Builder = class extends TypeBuilder {
        constructor() {
          super(AlgebraicType.I32);
        }
        index(algorithm = "btree") {
          return new I32ColumnBuilder(
            this,
            set(defaultMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new I32ColumnBuilder(this, set(defaultMetadata, { isUnique: true }));
        }
        primaryKey() {
          return new I32ColumnBuilder(
            this,
            set(defaultMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new I32ColumnBuilder(
            this,
            set(defaultMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new I32ColumnBuilder(
            this,
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new I32ColumnBuilder(this, set(defaultMetadata, { name }));
        }
      };
      I64Builder = class extends TypeBuilder {
        constructor() {
          super(AlgebraicType.I64);
        }
        index(algorithm = "btree") {
          return new I64ColumnBuilder(
            this,
            set(defaultMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new I64ColumnBuilder(this, set(defaultMetadata, { isUnique: true }));
        }
        primaryKey() {
          return new I64ColumnBuilder(
            this,
            set(defaultMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new I64ColumnBuilder(
            this,
            set(defaultMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new I64ColumnBuilder(
            this,
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new I64ColumnBuilder(this, set(defaultMetadata, { name }));
        }
      };
      I128Builder = class extends TypeBuilder {
        constructor() {
          super(AlgebraicType.I128);
        }
        index(algorithm = "btree") {
          return new I128ColumnBuilder(
            this,
            set(defaultMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new I128ColumnBuilder(
            this,
            set(defaultMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new I128ColumnBuilder(
            this,
            set(defaultMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new I128ColumnBuilder(
            this,
            set(defaultMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new I128ColumnBuilder(
            this,
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new I128ColumnBuilder(this, set(defaultMetadata, { name }));
        }
      };
      I256Builder = class extends TypeBuilder {
        constructor() {
          super(AlgebraicType.I256);
        }
        index(algorithm = "btree") {
          return new I256ColumnBuilder(
            this,
            set(defaultMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new I256ColumnBuilder(
            this,
            set(defaultMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new I256ColumnBuilder(
            this,
            set(defaultMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new I256ColumnBuilder(
            this,
            set(defaultMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new I256ColumnBuilder(
            this,
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new I256ColumnBuilder(this, set(defaultMetadata, { name }));
        }
      };
      F32Builder = class extends TypeBuilder {
        constructor() {
          super(AlgebraicType.F32);
        }
        default(value) {
          return new F32ColumnBuilder(
            this,
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new F32ColumnBuilder(this, set(defaultMetadata, { name }));
        }
      };
      F64Builder = class extends TypeBuilder {
        constructor() {
          super(AlgebraicType.F64);
        }
        default(value) {
          return new F64ColumnBuilder(
            this,
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new F64ColumnBuilder(this, set(defaultMetadata, { name }));
        }
      };
      BoolBuilder = class extends TypeBuilder {
        constructor() {
          super(AlgebraicType.Bool);
        }
        index(algorithm = "btree") {
          return new BoolColumnBuilder(
            this,
            set(defaultMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new BoolColumnBuilder(
            this,
            set(defaultMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new BoolColumnBuilder(
            this,
            set(defaultMetadata, { isPrimaryKey: true })
          );
        }
        default(value) {
          return new BoolColumnBuilder(
            this,
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new BoolColumnBuilder(this, set(defaultMetadata, { name }));
        }
      };
      StringBuilder = class extends TypeBuilder {
        constructor() {
          super(AlgebraicType.String);
        }
        index(algorithm = "btree") {
          return new StringColumnBuilder(
            this,
            set(defaultMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new StringColumnBuilder(
            this,
            set(defaultMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new StringColumnBuilder(
            this,
            set(defaultMetadata, { isPrimaryKey: true })
          );
        }
        default(value) {
          return new StringColumnBuilder(
            this,
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new StringColumnBuilder(this, set(defaultMetadata, { name }));
        }
      };
      ArrayBuilder = class extends TypeBuilder {
        constructor(element) {
          super(AlgebraicType.Array(element.algebraicType));
          __publicField(this, "element");
          this.element = element;
        }
        default(value) {
          return new ArrayColumnBuilder(
            this,
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new ArrayColumnBuilder(this, set(defaultMetadata, { name }));
        }
      };
      ByteArrayBuilder = class extends TypeBuilder {
        constructor() {
          super(AlgebraicType.Array(AlgebraicType.U8));
        }
        default(value) {
          return new ByteArrayColumnBuilder(
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new ByteArrayColumnBuilder(set(defaultMetadata, { name }));
        }
      };
      OptionBuilder = class extends TypeBuilder {
        constructor(value) {
          super(Option.getAlgebraicType(value.algebraicType));
          __publicField(this, "value");
          this.value = value;
        }
        default(value) {
          return new OptionColumnBuilder(
            this,
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new OptionColumnBuilder(this, set(defaultMetadata, { name }));
        }
      };
      ProductBuilder = class extends TypeBuilder {
        constructor(elements, name) {
          function elementsArrayFromElementsObj(obj) {
            return Object.keys(obj).map((key) => ({
              name: key,
              // Lazily resolve the underlying object's algebraicType.
              // This will call obj[key].algebraicType only when someone
              // actually reads this property.
              get algebraicType() {
                return obj[key].algebraicType;
              }
            }));
          }
          super(
            AlgebraicType.Product({
              elements: elementsArrayFromElementsObj(elements)
            })
          );
          __publicField(this, "typeName");
          __publicField(this, "elements");
          this.typeName = name;
          this.elements = elements;
        }
        default(value) {
          return new ProductColumnBuilder(
            this,
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new ProductColumnBuilder(this, set(defaultMetadata, { name }));
        }
      };
      ResultBuilder = class extends TypeBuilder {
        constructor(ok, err) {
          super(Result.getAlgebraicType(ok.algebraicType, err.algebraicType));
          __publicField(this, "ok");
          __publicField(this, "err");
          this.ok = ok;
          this.err = err;
        }
        default(value) {
          return new ResultColumnBuilder(this, set(defaultMetadata, { defaultValue: value }));
        }
      };
      UnitBuilder = class extends TypeBuilder {
        constructor() {
          super({ tag: "Product", value: { elements: [] } });
        }
      };
      RowBuilder = class extends TypeBuilder {
        constructor(row, name) {
          const mappedRow = Object.fromEntries(
            Object.entries(row).map(([colName, builder]) => [
              colName,
              builder instanceof ColumnBuilder ? builder : new ColumnBuilder(builder, {})
            ])
          );
          const elements = Object.keys(mappedRow).map((name2) => ({
            name: name2,
            get algebraicType() {
              return mappedRow[name2].typeBuilder.algebraicType;
            }
          }));
          super(AlgebraicType.Product({ elements }));
          __publicField(this, "row");
          __publicField(this, "typeName");
          this.row = mappedRow;
          this.typeName = name;
        }
      };
      SumBuilderImpl = class extends TypeBuilder {
        constructor(variants, name) {
          function variantsArrayFromVariantsObj(variants2) {
            return Object.keys(variants2).map((key) => ({
              name: key,
              // Lazily resolve the underlying object's algebraicType.
              // This will call obj[key].algebraicType only when someone
              // actually reads this property.
              get algebraicType() {
                return variants2[key].algebraicType;
              }
            }));
          }
          super(
            AlgebraicType.Sum({
              variants: variantsArrayFromVariantsObj(variants)
            })
          );
          __publicField(this, "variants");
          __publicField(this, "typeName");
          this.variants = variants;
          this.typeName = name;
          for (const key of Object.keys(variants)) {
            const desc = Object.getOwnPropertyDescriptor(variants, key);
            const isAccessor = !!desc && (typeof desc.get === "function" || typeof desc.set === "function");
            let isUnit2 = false;
            if (!isAccessor) {
              const variant = variants[key];
              isUnit2 = variant instanceof UnitBuilder;
            }
            if (isUnit2) {
              const constant = this.create(key);
              Object.defineProperty(this, key, {
                value: constant,
                writable: false,
                enumerable: true,
                configurable: false
              });
            } else {
              const fn = ((value) => this.create(key, value));
              Object.defineProperty(this, key, {
                value: fn,
                writable: false,
                enumerable: true,
                configurable: false
              });
            }
          }
        }
        create(tag, value) {
          return value === void 0 ? { tag } : { tag, value };
        }
        default(value) {
          return new SumColumnBuilder(
            this,
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new SumColumnBuilder(this, set(defaultMetadata, { name }));
        }
        index(algorithm = "btree") {
          return new SumColumnBuilder(
            this,
            set(defaultMetadata, { indexType: algorithm })
          );
        }
        primaryKey() {
          return new SumColumnBuilder(
            this,
            set(defaultMetadata, { isPrimaryKey: true })
          );
        }
      };
      SumBuilder = SumBuilderImpl;
      SimpleSumBuilderImpl = class extends SumBuilderImpl {
        index(algorithm = "btree") {
          return new SimpleSumColumnBuilder(
            this,
            set(defaultMetadata, { indexType: algorithm })
          );
        }
        primaryKey() {
          return new SimpleSumColumnBuilder(
            this,
            set(defaultMetadata, { isPrimaryKey: true })
          );
        }
      };
      ScheduleAtBuilder = class extends TypeBuilder {
        constructor() {
          super(schedule_at_default.getAlgebraicType());
        }
        default(value) {
          return new ScheduleAtColumnBuilder(
            this,
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new ScheduleAtColumnBuilder(this, set(defaultMetadata, { name }));
        }
      };
      IdentityBuilder = class extends TypeBuilder {
        constructor() {
          super(Identity.getAlgebraicType());
        }
        /** Marks the destination database column of an IDC outbox. */
        target() {
          return new IdentityColumnBuilder(this, { isTarget: true });
        }
        index(algorithm = "btree") {
          return new IdentityColumnBuilder(
            this,
            set(defaultMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new IdentityColumnBuilder(
            this,
            set(defaultMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new IdentityColumnBuilder(
            this,
            set(defaultMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new IdentityColumnBuilder(
            this,
            set(defaultMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new IdentityColumnBuilder(
            this,
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new IdentityColumnBuilder(this, set(defaultMetadata, { name }));
        }
      };
      ConnectionIdBuilder = class extends TypeBuilder {
        constructor() {
          super(ConnectionId.getAlgebraicType());
        }
        index(algorithm = "btree") {
          return new ConnectionIdColumnBuilder(
            this,
            set(defaultMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new ConnectionIdColumnBuilder(
            this,
            set(defaultMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new ConnectionIdColumnBuilder(
            this,
            set(defaultMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new ConnectionIdColumnBuilder(
            this,
            set(defaultMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new ConnectionIdColumnBuilder(
            this,
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new ConnectionIdColumnBuilder(this, set(defaultMetadata, { name }));
        }
      };
      TimestampBuilder = class extends TypeBuilder {
        constructor() {
          super(Timestamp.getAlgebraicType());
        }
        index(algorithm = "btree") {
          return new TimestampColumnBuilder(
            this,
            set(defaultMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new TimestampColumnBuilder(
            this,
            set(defaultMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new TimestampColumnBuilder(
            this,
            set(defaultMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new TimestampColumnBuilder(
            this,
            set(defaultMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new TimestampColumnBuilder(
            this,
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new TimestampColumnBuilder(this, set(defaultMetadata, { name }));
        }
      };
      TimeDurationBuilder = class extends TypeBuilder {
        constructor() {
          super(TimeDuration.getAlgebraicType());
        }
        index(algorithm = "btree") {
          return new TimeDurationColumnBuilder(
            this,
            set(defaultMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new TimeDurationColumnBuilder(
            this,
            set(defaultMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new TimeDurationColumnBuilder(
            this,
            set(defaultMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new TimeDurationColumnBuilder(
            this,
            set(defaultMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new TimeDurationColumnBuilder(
            this,
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new TimeDurationColumnBuilder(this, set(defaultMetadata, { name }));
        }
      };
      UuidBuilder = class extends TypeBuilder {
        constructor() {
          super(Uuid.getAlgebraicType());
        }
        index(algorithm = "btree") {
          return new UuidColumnBuilder(
            this,
            set(defaultMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new UuidColumnBuilder(
            this,
            set(defaultMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new UuidColumnBuilder(
            this,
            set(defaultMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new UuidColumnBuilder(
            this,
            set(defaultMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new UuidColumnBuilder(
            this,
            set(defaultMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new UuidColumnBuilder(this, set(defaultMetadata, { name }));
        }
      };
      defaultMetadata = {};
      ColumnBuilder = class _ColumnBuilder {
        constructor(typeBuilder, metadata) {
          __publicField(this, "typeBuilder");
          __publicField(this, "columnMetadata");
          this.typeBuilder = typeBuilder;
          this.columnMetadata = metadata;
        }
        /** Match this column to a receiver parameter in an outbox table. */
        param(opts) {
          return new _ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { paramName: opts.name })
          );
        }
        serialize(writer, value) {
          this.typeBuilder.serialize(writer, value);
        }
        deserialize(reader) {
          return this.typeBuilder.deserialize(reader);
        }
      };
      U8ColumnBuilder = class _U8ColumnBuilder extends ColumnBuilder {
        index(algorithm = "btree") {
          return new _U8ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new _U8ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new _U8ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new _U8ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new _U8ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, {
              defaultValue: value
            })
          );
        }
        name(name) {
          return new _U8ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { name })
          );
        }
      };
      U16ColumnBuilder = class _U16ColumnBuilder extends ColumnBuilder {
        index(algorithm = "btree") {
          return new _U16ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new _U16ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new _U16ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new _U16ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new _U16ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, {
              defaultValue: value
            })
          );
        }
        name(name) {
          return new _U16ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { name })
          );
        }
      };
      U32ColumnBuilder = class _U32ColumnBuilder extends ColumnBuilder {
        index(algorithm = "btree") {
          return new _U32ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new _U32ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new _U32ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new _U32ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new _U32ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, {
              defaultValue: value
            })
          );
        }
        name(name) {
          return new _U32ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { name })
          );
        }
      };
      U64ColumnBuilder = class _U64ColumnBuilder extends ColumnBuilder {
        index(algorithm = "btree") {
          return new _U64ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new _U64ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new _U64ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new _U64ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new _U64ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, {
              defaultValue: value
            })
          );
        }
        name(name) {
          return new _U64ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { name })
          );
        }
      };
      U128ColumnBuilder = class _U128ColumnBuilder extends ColumnBuilder {
        index(algorithm = "btree") {
          return new _U128ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new _U128ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new _U128ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new _U128ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new _U128ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, {
              defaultValue: value
            })
          );
        }
        name(name) {
          return new _U128ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { name })
          );
        }
      };
      U256ColumnBuilder = class _U256ColumnBuilder extends ColumnBuilder {
        index(algorithm = "btree") {
          return new _U256ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new _U256ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new _U256ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new _U256ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new _U256ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, {
              defaultValue: value
            })
          );
        }
        name(name) {
          return new _U256ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { name })
          );
        }
      };
      I8ColumnBuilder = class _I8ColumnBuilder extends ColumnBuilder {
        index(algorithm = "btree") {
          return new _I8ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new _I8ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new _I8ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new _I8ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new _I8ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, {
              defaultValue: value
            })
          );
        }
        name(name) {
          return new _I8ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { name })
          );
        }
      };
      I16ColumnBuilder = class _I16ColumnBuilder extends ColumnBuilder {
        index(algorithm = "btree") {
          return new _I16ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new _I16ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new _I16ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new _I16ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new _I16ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, {
              defaultValue: value
            })
          );
        }
        name(name) {
          return new _I16ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { name })
          );
        }
      };
      I32ColumnBuilder = class _I32ColumnBuilder extends ColumnBuilder {
        index(algorithm = "btree") {
          return new _I32ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new _I32ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new _I32ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new _I32ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new _I32ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, {
              defaultValue: value
            })
          );
        }
        name(name) {
          return new _I32ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { name })
          );
        }
      };
      I64ColumnBuilder = class _I64ColumnBuilder extends ColumnBuilder {
        index(algorithm = "btree") {
          return new _I64ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new _I64ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new _I64ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new _I64ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new _I64ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, {
              defaultValue: value
            })
          );
        }
        name(name) {
          return new _I64ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { name })
          );
        }
      };
      I128ColumnBuilder = class _I128ColumnBuilder extends ColumnBuilder {
        index(algorithm = "btree") {
          return new _I128ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new _I128ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new _I128ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new _I128ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new _I128ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, {
              defaultValue: value
            })
          );
        }
        name(name) {
          return new _I128ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { name })
          );
        }
      };
      I256ColumnBuilder = class _I256ColumnBuilder extends ColumnBuilder {
        index(algorithm = "btree") {
          return new _I256ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new _I256ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new _I256ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isPrimaryKey: true })
          );
        }
        autoInc() {
          return new _I256ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isAutoIncrement: true })
          );
        }
        default(value) {
          return new _I256ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, {
              defaultValue: value
            })
          );
        }
        name(name) {
          return new _I256ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { name })
          );
        }
      };
      F32ColumnBuilder = class _F32ColumnBuilder extends ColumnBuilder {
        default(value) {
          return new _F32ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, {
              defaultValue: value
            })
          );
        }
        name(name) {
          return new _F32ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { name })
          );
        }
      };
      F64ColumnBuilder = class _F64ColumnBuilder extends ColumnBuilder {
        default(value) {
          return new _F64ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, {
              defaultValue: value
            })
          );
        }
        name(name) {
          return new _F64ColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { name })
          );
        }
      };
      BoolColumnBuilder = class _BoolColumnBuilder extends ColumnBuilder {
        index(algorithm = "btree") {
          return new _BoolColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new _BoolColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new _BoolColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isPrimaryKey: true })
          );
        }
        default(value) {
          return new _BoolColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, {
              defaultValue: value
            })
          );
        }
        name(name) {
          return new _BoolColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { name })
          );
        }
      };
      StringColumnBuilder = class _StringColumnBuilder extends ColumnBuilder {
        index(algorithm = "btree") {
          return new _StringColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new _StringColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new _StringColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isPrimaryKey: true })
          );
        }
        default(value) {
          return new _StringColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, {
              defaultValue: value
            })
          );
        }
        name(name) {
          return new _StringColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { name })
          );
        }
      };
      ArrayColumnBuilder = class _ArrayColumnBuilder extends ColumnBuilder {
        default(value) {
          return new _ArrayColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, {
              defaultValue: value
            })
          );
        }
        name(name) {
          return new _ArrayColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { name })
          );
        }
      };
      ByteArrayColumnBuilder = class _ByteArrayColumnBuilder extends ColumnBuilder {
        constructor(metadata) {
          super(new TypeBuilder(AlgebraicType.Array(AlgebraicType.U8)), metadata);
        }
        default(value) {
          return new _ByteArrayColumnBuilder(
            set(this.columnMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new _ByteArrayColumnBuilder(set(this.columnMetadata, { name }));
        }
      };
      OptionColumnBuilder = class _OptionColumnBuilder extends ColumnBuilder {
        default(value) {
          return new _OptionColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, {
              defaultValue: value
            })
          );
        }
        name(name) {
          return new _OptionColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { name })
          );
        }
      };
      ResultColumnBuilder = class _ResultColumnBuilder extends ColumnBuilder {
        constructor(typeBuilder, metadata) {
          super(typeBuilder, metadata);
        }
        default(value) {
          return new _ResultColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, {
              defaultValue: value
            })
          );
        }
      };
      ProductColumnBuilder = class _ProductColumnBuilder extends ColumnBuilder {
        default(value) {
          return new _ProductColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new _ProductColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { name })
          );
        }
      };
      SumColumnBuilder = class _SumColumnBuilder extends ColumnBuilder {
        default(value) {
          return new _SumColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new _SumColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { name })
          );
        }
        index(algorithm = "btree") {
          return new _SumColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { indexType: algorithm })
          );
        }
        primaryKey() {
          return new _SumColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isPrimaryKey: true })
          );
        }
      };
      SimpleSumColumnBuilder = class _SimpleSumColumnBuilder extends SumColumnBuilder {
        index(algorithm = "btree") {
          return new _SimpleSumColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { indexType: algorithm })
          );
        }
        primaryKey() {
          return new _SimpleSumColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isPrimaryKey: true })
          );
        }
      };
      ScheduleAtColumnBuilder = class _ScheduleAtColumnBuilder extends ColumnBuilder {
        default(value) {
          return new _ScheduleAtColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new _ScheduleAtColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { name })
          );
        }
      };
      IdentityColumnBuilder = class _IdentityColumnBuilder extends ColumnBuilder {
        target() {
          return new _IdentityColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isTarget: true })
          );
        }
        index(algorithm = "btree") {
          return new _IdentityColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new _IdentityColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new _IdentityColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isPrimaryKey: true })
          );
        }
        default(value) {
          return new _IdentityColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new _IdentityColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { name })
          );
        }
      };
      ConnectionIdColumnBuilder = class _ConnectionIdColumnBuilder extends ColumnBuilder {
        index(algorithm = "btree") {
          return new _ConnectionIdColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new _ConnectionIdColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new _ConnectionIdColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isPrimaryKey: true })
          );
        }
        default(value) {
          return new _ConnectionIdColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new _ConnectionIdColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { name })
          );
        }
      };
      TimestampColumnBuilder = class _TimestampColumnBuilder extends ColumnBuilder {
        index(algorithm = "btree") {
          return new _TimestampColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new _TimestampColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new _TimestampColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isPrimaryKey: true })
          );
        }
        default(value) {
          return new _TimestampColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new _TimestampColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { name })
          );
        }
      };
      TimeDurationColumnBuilder = class _TimeDurationColumnBuilder extends ColumnBuilder {
        index(algorithm = "btree") {
          return new _TimeDurationColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new _TimeDurationColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new _TimeDurationColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isPrimaryKey: true })
          );
        }
        default(value) {
          return new _TimeDurationColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new _TimeDurationColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { name })
          );
        }
      };
      UuidColumnBuilder = class _UuidColumnBuilder extends ColumnBuilder {
        index(algorithm = "btree") {
          return new _UuidColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { indexType: algorithm })
          );
        }
        unique() {
          return new _UuidColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isUnique: true })
          );
        }
        primaryKey() {
          return new _UuidColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { isPrimaryKey: true })
          );
        }
        default(value) {
          return new _UuidColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { defaultValue: value })
          );
        }
        name(name) {
          return new _UuidColumnBuilder(
            this.typeBuilder,
            set(this.columnMetadata, { name })
          );
        }
      };
      RefBuilder = class extends TypeBuilder {
        constructor(ref) {
          super(AlgebraicType.Ref(ref));
          __publicField(this, "ref");
          /** The phantom type of the pointee of this ref. */
          __publicField(this, "__spacetimeType");
          this.ref = ref;
        }
      };
      enumImpl = ((nameOrObj, maybeObj) => {
        let obj = nameOrObj;
        let name = void 0;
        if (typeof nameOrObj === "string") {
          if (!maybeObj) {
            throw new TypeError(
              "When providing a name, you must also provide the variants object or array."
            );
          }
          obj = maybeObj;
          name = nameOrObj;
        }
        if (Array.isArray(obj)) {
          const simpleVariantsObj = {};
          for (const variant of obj) {
            simpleVariantsObj[variant] = new UnitBuilder();
          }
          return new SimpleSumBuilderImpl(simpleVariantsObj, name);
        }
        return new SumBuilder(obj, name);
      });
      t = {
        /**
         * Creates a new `Bool` {@link AlgebraicType} to be used in table definitions
         * Represented as `boolean` in TypeScript.
         * @returns A new {@link BoolBuilder} instance
         */
        bool: () => new BoolBuilder(),
        /**
         * Creates a new `String` {@link AlgebraicType} to be used in table definitions
         * Represented as `string` in TypeScript.
         * @returns A new {@link StringBuilder} instance
         */
        string: () => new StringBuilder(),
        /**
         * Creates a new `F64` {@link AlgebraicType} to be used in table definitions
         * Represented as `number` in TypeScript.
         * @returns A new {@link F64Builder} instance
         */
        number: () => new F64Builder(),
        /**
         * Creates a new `I8` {@link AlgebraicType} to be used in table definitions
         * Represented as `number` in TypeScript.
         * @returns A new {@link I8Builder} instance
         */
        i8: () => new I8Builder(),
        /**
         * Creates a new `U8` {@link AlgebraicType} to be used in table definitions
         * Represented as `number` in TypeScript.
         * @returns A new {@link U8Builder} instance
         */
        u8: () => new U8Builder(),
        /**
         * Creates a new `I16` {@link AlgebraicType} to be used in table definitions
         * Represented as `number` in TypeScript.
         * @returns A new {@link I16Builder} instance
         */
        i16: () => new I16Builder(),
        /**
         * Creates a new `U16` {@link AlgebraicType} to be used in table definitions
         * Represented as `number` in TypeScript.
         * @returns A new {@link U16Builder} instance
         */
        u16: () => new U16Builder(),
        /**
         * Creates a new `I32` {@link AlgebraicType} to be used in table definitions
         * Represented as `number` in TypeScript.
         * @returns A new {@link I32Builder} instance
         */
        i32: () => new I32Builder(),
        /**
         * Creates a new `U32` {@link AlgebraicType} to be used in table definitions
         * Represented as `number` in TypeScript.
         * @returns A new {@link U32Builder} instance
         */
        u32: () => new U32Builder(),
        /**
         * Creates a new `I64` {@link AlgebraicType} to be used in table definitions
         * Represented as `bigint` in TypeScript.
         * @returns A new {@link I64Builder} instance
         */
        i64: () => new I64Builder(),
        /**
         * Creates a new `U64` {@link AlgebraicType} to be used in table definitions
         * Represented as `bigint` in TypeScript.
         * @returns A new {@link U64Builder} instance
         */
        u64: () => new U64Builder(),
        /**
         * Creates a new `I128` {@link AlgebraicType} to be used in table definitions
         * Represented as `bigint` in TypeScript.
         * @returns A new {@link I128Builder} instance
         */
        i128: () => new I128Builder(),
        /**
         * Creates a new `U128` {@link AlgebraicType} to be used in table definitions
         * Represented as `bigint` in TypeScript.
         * @returns A new {@link U128Builder} instance
         */
        u128: () => new U128Builder(),
        /**
         * Creates a new `I256` {@link AlgebraicType} to be used in table definitions
         * Represented as `bigint` in TypeScript.
         * @returns A new {@link I256Builder} instance
         */
        i256: () => new I256Builder(),
        /**
         * Creates a new `U256` {@link AlgebraicType} to be used in table definitions
         * Represented as `bigint` in TypeScript.
         * @returns A new {@link U256Builder} instance
         */
        u256: () => new U256Builder(),
        /**
         * Creates a new `F32` {@link AlgebraicType} to be used in table definitions
         * Represented as `number` in TypeScript.
         * @returns A new {@link F32Builder} instance
         */
        f32: () => new F32Builder(),
        /**
         * Creates a new `F64` {@link AlgebraicType} to be used in table definitions
         * Represented as `number` in TypeScript.
         * @returns A new {@link F64Builder} instance
         */
        f64: () => new F64Builder(),
        /**
         * Creates a new `Product` {@link AlgebraicType} to be used in table definitions. Product types in SpacetimeDB
         * are essentially the same as objects in JavaScript/TypeScript.
         * Properties of the object must also be {@link TypeBuilder}s.
         * Represented as an object with specific properties in TypeScript.
         *
         * @param name (optional) A display name for the product type. If omitted, an anonymous product type is created.
         * @param obj The object defining the properties of the type, whose property
         * values must be {@link TypeBuilder}s.
         * @returns A new {@link ProductBuilder} instance.
         */
        object: ((nameOrObj, maybeObj) => {
          if (typeof nameOrObj === "string") {
            if (!maybeObj) {
              throw new TypeError(
                "When providing a name, you must also provide the object."
              );
            }
            return new ProductBuilder(maybeObj, nameOrObj);
          }
          return new ProductBuilder(nameOrObj, void 0);
        }),
        /**
         * Creates a new `Row` {@link AlgebraicType} to be used in table definitions. Row types in SpacetimeDB
         * are similar to `Product` types, but are specifically used to define the schema of a table row.
         * Properties of the object must also be {@link TypeBuilder} or {@link ColumnBuilder}s.
         *
         * You can represent a `Row` as either a {@link RowObj} or an {@link RowBuilder} type when
         * defining a table schema.
         *
         * The {@link RowBuilder} type is useful when you want to create a type which can be used anywhere
         * a {@link TypeBuilder} is accepted, such as in nested objects or arrays, or as the argument
         * to a scheduled function.
         *
         * @param obj The object defining the properties of the row, whose property
         * values must be {@link TypeBuilder}s or {@link ColumnBuilder}s.
         * @returns A new {@link RowBuilder} instance
         */
        row: ((nameOrObj, maybeObj) => {
          const [obj, name] = typeof nameOrObj === "string" ? [maybeObj, nameOrObj] : [nameOrObj, void 0];
          return new RowBuilder(obj, name);
        }),
        /**
         * Creates a new `Array` {@link AlgebraicType} to be used in table definitions.
         * Represented as an array in TypeScript.
         * @param element The element type of the array, which must be a `TypeBuilder`.
         * @returns A new {@link ArrayBuilder} instance
         */
        array(e) {
          return new ArrayBuilder(e);
        },
        enum: enumImpl,
        /**
         * This is a special helper function for conveniently creating `Product` type columns with no fields.
         *
         * @returns A new {@link ProductBuilder} instance with no fields.
         */
        unit() {
          return new UnitBuilder();
        },
        /**
         * Creates a lazily-evaluated {@link TypeBuilder}. This is useful for creating
         * recursive types, such as a tree or linked list.
         * @param thunk A function that returns a {@link TypeBuilder}.
         * @returns A proxy {@link TypeBuilder} that evaluates the thunk on first access.
         */
        lazy(thunk) {
          let cached = null;
          const get = () => cached ?? (cached = thunk());
          const proxy = new Proxy({}, {
            get(_t, prop, recv) {
              const target = get();
              const val = Reflect.get(target, prop, recv);
              return typeof val === "function" ? val.bind(target) : val;
            },
            set(_t, prop, value, recv) {
              return Reflect.set(get(), prop, value, recv);
            },
            has(_t, prop) {
              return prop in get();
            },
            ownKeys() {
              return Reflect.ownKeys(get());
            },
            getOwnPropertyDescriptor(_t, prop) {
              return Object.getOwnPropertyDescriptor(get(), prop);
            },
            getPrototypeOf() {
              return Object.getPrototypeOf(get());
            }
          });
          return proxy;
        },
        /**
         * This is a special helper function for conveniently creating {@link ScheduleAt} type columns.
         * @returns A new ColumnBuilder instance with the {@link ScheduleAt} type.
         */
        scheduleAt: () => {
          return new ScheduleAtBuilder();
        },
        /**
         * This is a convenience method for creating a column with the {@link Option} type.
         * You can create a column of the same type by constructing an enum with a `some` and `none` variant.
         * @param value The type of the value contained in the `some` variant of the `Option`.
         * @returns A new {@link OptionBuilder} instance with the {@link Option} type.
         */
        option(value) {
          return new OptionBuilder(value);
        },
        /**
         * This is a convenience method for creating a column with the {@link Result} type.
         * You can create a column of the same type by constructing an enum with an `ok` and `err` variant.
         * @param ok The type of the value contained in the `ok` variant of the `Result`.
         * @param err The type of the value contained in the `err` variant of the `Result`.
         * @returns A new {@link ResultBuilder} instance with the {@link Result} type.
         */
        result(ok, err) {
          return new ResultBuilder(ok, err);
        },
        /**
         * This is a convenience method for creating a column with the {@link Identity} type.
         * You can create a column of the same type by constructing an `object` with a single `__identity__` element.
         * @returns A new {@link TypeBuilder} instance with the {@link Identity} type.
         */
        identity: () => {
          return new IdentityBuilder();
        },
        /**
         * This is a convenience method for creating a column with the {@link ConnectionId} type.
         * You can create a column of the same type by constructing an `object` with a single `__connection_id__` element.
         * @returns A new {@link TypeBuilder} instance with the {@link ConnectionId} type.
         */
        connectionId: () => {
          return new ConnectionIdBuilder();
        },
        /**
         * This is a convenience method for creating a column with the {@link Timestamp} type.
         * You can create a column of the same type by constructing an `object` with a single `__timestamp_micros_since_unix_epoch__` element.
         * @returns A new {@link TypeBuilder} instance with the {@link Timestamp} type.
         */
        timestamp: () => {
          return new TimestampBuilder();
        },
        /**
         * This is a convenience method for creating a column with the {@link TimeDuration} type.
         * You can create a column of the same type by constructing an `object` with a single `__time_duration_micros__` element.
         * @returns A new {@link TypeBuilder} instance with the {@link TimeDuration} type.
         */
        timeDuration: () => {
          return new TimeDurationBuilder();
        },
        /**
         * This is a convenience method for creating a column with the {@link Uuid} type.
         * You can create a column of the same type by constructing an `object` with a single `__uuid__` element.
         * @returns A new {@link TypeBuilder} instance with the {@link Uuid} type.
         */
        uuid: () => {
          return new UuidBuilder();
        },
        /**
         * This is a convenience method for creating a column with the `ByteArray` type.
         * You can create a column of the same type by constructing an `array` of `u8`.
         * The TypeScript representation is {@link Uint8Array}.
         * @returns A new {@link ByteArrayBuilder} instance with the `ByteArray` type.
         */
        byteArray: () => {
          return new ByteArrayBuilder();
        }
      };
      BsatnRowList = t.object("BsatnRowList", {
        get sizeHint() {
          return RowSizeHint;
        },
        rowsData: t.byteArray()
      });
      CallProcedure = t.object("CallProcedure", {
        requestId: t.u32(),
        flags: t.u8(),
        procedure: t.string(),
        args: t.byteArray()
      });
      CallReducer = t.object("CallReducer", {
        requestId: t.u32(),
        flags: t.u8(),
        reducer: t.string(),
        args: t.byteArray()
      });
      ClientMessage = t.enum("ClientMessage", {
        get Subscribe() {
          return Subscribe;
        },
        get Unsubscribe() {
          return Unsubscribe;
        },
        get OneOffQuery() {
          return OneOffQuery;
        },
        get CallReducer() {
          return CallReducer;
        },
        get CallProcedure() {
          return CallProcedure;
        },
        get SubscribeBatch() {
          return SubscribeBatch;
        }
      });
      EventTableRows = t.object("EventTableRows", {
        get events() {
          return BsatnRowList;
        }
      });
      InitialConnection = t.object("InitialConnection", {
        identity: t.identity(),
        connectionId: t.connectionId(),
        token: t.string()
      });
      OneOffQuery = t.object("OneOffQuery", {
        requestId: t.u32(),
        queryString: t.string()
      });
      OneOffQueryResult = t.object("OneOffQueryResult", {
        requestId: t.u32(),
        get result() {
          return t.result(QueryRows, t.string());
        }
      });
      PersistentTableRows = t.object("PersistentTableRows", {
        get inserts() {
          return BsatnRowList;
        },
        get deletes() {
          return BsatnRowList;
        }
      });
      ProcedureResult = t.object("ProcedureResult", {
        get status() {
          return ProcedureStatus;
        },
        timestamp: t.timestamp(),
        totalHostExecutionDuration: t.timeDuration(),
        requestId: t.u32()
      });
      ProcedureStatus = t.enum("ProcedureStatus", {
        Returned: t.byteArray(),
        InternalError: t.string()
      });
      QueryRows = t.object("QueryRows", {
        get tables() {
          return t.array(SingleTableRows);
        }
      });
      QuerySetId = t.object("QuerySetId", {
        id: t.u32()
      });
      QuerySetUpdate = t.object("QuerySetUpdate", {
        get querySetId() {
          return QuerySetId;
        },
        get tables() {
          return t.array(TableUpdate);
        }
      });
      ReducerOk = t.object("ReducerOk", {
        retValue: t.byteArray(),
        get transactionUpdate() {
          return TransactionUpdate;
        }
      });
      ReducerOutcome = t.enum("ReducerOutcome", {
        get Ok() {
          return ReducerOk;
        },
        OkEmpty: t.unit(),
        Err: t.byteArray(),
        InternalError: t.string()
      });
      ReducerResult = t.object("ReducerResult", {
        requestId: t.u32(),
        timestamp: t.timestamp(),
        get result() {
          return ReducerOutcome;
        }
      });
      RowSizeHint = t.enum("RowSizeHint", {
        FixedSize: t.u16(),
        RowOffsets: t.array(t.u64())
      });
      ServerMessage = t.enum("ServerMessage", {
        get InitialConnection() {
          return InitialConnection;
        },
        get SubscribeApplied() {
          return SubscribeApplied;
        },
        get UnsubscribeApplied() {
          return UnsubscribeApplied;
        },
        get SubscriptionError() {
          return SubscriptionError;
        },
        get TransactionUpdate() {
          return TransactionUpdate;
        },
        get OneOffQueryResult() {
          return OneOffQueryResult;
        },
        get ReducerResult() {
          return ReducerResult;
        },
        get ProcedureResult() {
          return ProcedureResult;
        },
        get SubscribeBatchApplied() {
          return SubscribeBatchApplied;
        }
      });
      SingleTableRows = t.object("SingleTableRows", {
        table: t.string(),
        get rows() {
          return BsatnRowList;
        }
      });
      Subscribe = t.object("Subscribe", {
        requestId: t.u32(),
        get querySetId() {
          return QuerySetId;
        },
        queryStrings: t.array(t.string())
      });
      SubscribeApplied = t.object("SubscribeApplied", {
        requestId: t.u32(),
        get querySetId() {
          return QuerySetId;
        },
        get rows() {
          return QueryRows;
        }
      });
      SubscribeBatch = t.object("SubscribeBatch", {
        requestId: t.u32(),
        get sets() {
          return t.array(SubscribeSet);
        }
      });
      SubscribeBatchApplied = t.object("SubscribeBatchApplied", {
        requestId: t.u32(),
        get results() {
          return t.array(SubscribeSetResult);
        }
      });
      SubscribeSet = t.object("SubscribeSet", {
        get querySetId() {
          return QuerySetId;
        },
        queryStrings: t.array(t.string())
      });
      SubscribeSetOutcome = t.enum("SubscribeSetOutcome", {
        get Applied() {
          return QueryRows;
        },
        Error: t.string()
      });
      SubscribeSetResult = t.object("SubscribeSetResult", {
        get querySetId() {
          return QuerySetId;
        },
        get outcome() {
          return SubscribeSetOutcome;
        }
      });
      SubscriptionError = t.object("SubscriptionError", {
        requestId: t.option(t.u32()),
        get querySetId() {
          return QuerySetId;
        },
        error: t.string()
      });
      TableUpdate = t.object("TableUpdate", {
        tableName: t.string(),
        get rows() {
          return t.array(TableUpdateRows);
        }
      });
      TableUpdateRows = t.enum("TableUpdateRows", {
        get PersistentTable() {
          return PersistentTableRows;
        },
        get EventTable() {
          return EventTableRows;
        }
      });
      TransactionUpdate = t.object("TransactionUpdate", {
        get querySets() {
          return t.array(QuerySetUpdate);
        }
      });
      Unsubscribe = t.object("Unsubscribe", {
        requestId: t.u32(),
        get querySetId() {
          return QuerySetId;
        },
        get flags() {
          return UnsubscribeFlags;
        }
      });
      UnsubscribeApplied = t.object("UnsubscribeApplied", {
        requestId: t.u32(),
        get querySetId() {
          return QuerySetId;
        },
        get rows() {
          return t.option(QueryRows);
        }
      });
      UnsubscribeFlags = t.enum("UnsubscribeFlags", {
        Default: t.unit(),
        SendDroppedRows: t.unit()
      });
      LogLevelIdentifierIcon = {
        component: "\u{1F4E6}",
        info: "\u2139\uFE0F",
        warn: "\u26A0\uFE0F",
        error: "\u274C",
        debug: "\u{1F41B}",
        trace: "\u{1F50D}"
      };
      LogStyle = {
        component: "color: #fff; background-color: #8D6FDD; padding: 2px 5px; border-radius: 3px;",
        info: "color: #fff; background-color: #007bff; padding: 2px 5px; border-radius: 3px;",
        warn: "color: #fff; background-color: #ffc107; padding: 2px 5px; border-radius: 3px;",
        error: "color: #fff; background-color: #dc3545; padding: 2px 5px; border-radius: 3px;",
        debug: "color: #fff; background-color: #28a745; padding: 2px 5px; border-radius: 3px;",
        trace: "color: #fff; background-color: #17a2b8; padding: 2px 5px; border-radius: 3px;"
      };
      LogTextStyle = {
        component: "color: #8D6FDD;",
        info: "color: #007bff;",
        warn: "color: #ffc107;",
        error: "color: #dc3545;",
        debug: "color: #28a745;",
        trace: "color: #17a2b8;"
      };
      LogLevelRank = {
        error: 0,
        warn: 1,
        info: 2,
        debug: 3,
        trace: 4
      };
      globalLogLevel = "info";
      shouldLog = (level) => LogLevelRank[level] <= LogLevelRank[globalLogLevel];
      resolveLazy = (v) => typeof v === "function" ? v() : v;
      toHex = (bytes) => Array.from(bytes).map((b) => b.toString(16).padStart(2, "0")).join("");
      ARRAY_TRUNCATION_THRESHOLD = 25;
      ARRAY_PREVIEW_COUNT = 10;
      SENSITIVE_KEYS = /* @__PURE__ */ new Set([
        "token",
        "authToken",
        "authorization",
        "accessToken",
        "refreshToken"
      ]);
      stringify2 = (value) => stringify(value, (key, current) => {
        if (SENSITIVE_KEYS.has(key)) {
          return "[REDACTED]";
        }
        if (current && typeof current === "object" && "__identity__" in current && typeof current.__identity__ === "bigint") {
          return u256ToHexString(
            current.__identity__
          );
        }
        if (current && typeof current === "object" && "__connection_id__" in current && typeof current.__connection_id__ === "bigint") {
          return u128ToHexString(
            current.__connection_id__
          );
        }
        if (current instanceof Uint8Array) {
          if (current.length < 25) {
            return `0x${toHex(current)}`;
          }
          const head = current.subarray(0, 10);
          return `Uint8Array(len=${current.length}, head=0x${toHex(head)})`;
        }
        if (Array.isArray(current) && current.length >= ARRAY_TRUNCATION_THRESHOLD) {
          const head = stringify(current.slice(0, ARRAY_PREVIEW_COUNT));
          return `Array(len=${current.length}, head=${head ?? "[]"})`;
        }
        return current;
      });
      stdbLogger = (level, message, ...args) => {
        if (!shouldLog(level)) {
          return;
        }
        const resolvedMessage = resolveLazy(message);
        const resolvedArgs = args.map(resolveLazy);
        console.log(
          `%c${LogLevelIdentifierIcon[level]} ${level.toUpperCase()}%c ${resolvedMessage}`,
          LogStyle[level],
          LogTextStyle[level],
          ...resolvedArgs
        );
      };
      EventEmitter = (_a8 = class {
        constructor() {
          __privateAdd(this, _events, /* @__PURE__ */ new Map());
        }
        on(event, callback) {
          let callbacks = __privateGet(this, _events).get(event);
          if (!callbacks) {
            callbacks = /* @__PURE__ */ new Set();
            __privateGet(this, _events).set(event, callbacks);
          }
          callbacks.add(callback);
        }
        off(event, callback) {
          const callbacks = __privateGet(this, _events).get(event);
          if (!callbacks) {
            return;
          }
          callbacks.delete(callback);
        }
        emit(event, ...args) {
          const callbacks = __privateGet(this, _events).get(event);
          if (!callbacks) {
            return;
          }
          for (const callback of callbacks) {
            try {
              callback(...args);
            } catch (e) {
              stdbLogger("error", "A callback threw", e);
            }
          }
        }
      }, _events = new WeakMap(), _a8);
      scalarCompare = (x, y) => {
        if (x === y) return 0;
        return x < y ? -1 : 1;
      };
      isRange = (arg) => arg && typeof arg === "object" && "from" in arg && "to" in arg;
      inRange = (value, range) => {
        const { from, to } = range;
        if (from.tag !== "unbounded") {
          const c = scalarCompare(value, from.value);
          if (c < 0) return false;
          if (c === 0 && from.tag === "excluded") return false;
        }
        if (to.tag !== "unbounded") {
          const c = scalarCompare(value, to.value);
          if (c > 0) return false;
          if (c === 0 && to.tag === "excluded") return false;
        }
        return true;
      };
      newIndexNode = () => ({
        rows: /* @__PURE__ */ new Map(),
        children: /* @__PURE__ */ new Map()
      });
      TableCacheImpl = (_a9 = class {
        /**
         * @param name the table name
         * @param primaryKeyCol column index designated as `#[primarykey]`
         * @param primaryKey column name designated as `#[primarykey]`
         * @param entityClass the entityClass
         */
        constructor(tableDef) {
          __privateAdd(this, _TableCacheImpl_instances);
          __publicField(this, "hasPrimaryKey");
          __publicField(this, "rows");
          __publicField(this, "tableDef");
          __privateAdd(this, _indexes, []);
          __publicField(this, "emitter");
          /** Delete every cached reference, including overlaps between subscriptions. */
          __publicField(this, "snapshotDeleteOperations", () => {
            const operations = [];
            for (const [rowId, [row, refCount]] of this.rows) {
              for (let i = 0; i < refCount; i++) {
                operations.push({ type: "delete", rowId, row });
              }
            }
            return operations;
          });
          __publicField(this, "applyOperations", (operations, ctx, options) => {
            const pendingCallbacks = [];
            if (this.tableDef.isEvent) {
              for (const op of operations) {
                if (op.type === "insert") {
                  pendingCallbacks.push({
                    type: "insert",
                    table: this.tableDef.sourceName,
                    cb: () => {
                      this.emitter.emit("insert", ctx, op.row);
                    }
                  });
                }
              }
              return pendingCallbacks;
            }
            if (this.hasPrimaryKey || options?.skipIdenticalUpdates) {
              const insertMap = /* @__PURE__ */ new Map();
              const deleteMap = /* @__PURE__ */ new Map();
              for (const op of operations) {
                if (op.type === "insert") {
                  const [_, prevCount] = insertMap.get(op.rowId) || [op, 0];
                  insertMap.set(op.rowId, [op, prevCount + 1]);
                } else {
                  const [_, prevCount] = deleteMap.get(op.rowId) || [op, 0];
                  deleteMap.set(op.rowId, [op, prevCount + 1]);
                }
              }
              for (const [primaryKey, [insertOp, refCount]] of insertMap) {
                const deleteEntry = deleteMap.get(primaryKey);
                if (deleteEntry) {
                  const [_, deleteCount] = deleteEntry;
                  const refCountDelta = refCount - deleteCount;
                  const maybeCb = this.update(
                    ctx,
                    primaryKey,
                    insertOp.row,
                    refCountDelta,
                    options?.skipIdenticalUpdates
                  );
                  if (maybeCb) {
                    pendingCallbacks.push(maybeCb);
                  }
                  deleteMap.delete(primaryKey);
                } else {
                  const maybeCb = this.insert(ctx, insertOp, refCount);
                  if (maybeCb) {
                    pendingCallbacks.push(maybeCb);
                  }
                }
              }
              for (const [deleteOp, refCount] of deleteMap.values()) {
                const maybeCb = this.delete(ctx, deleteOp, refCount);
                if (maybeCb) {
                  pendingCallbacks.push(maybeCb);
                }
              }
            } else {
              for (const op of operations) {
                if (op.type === "insert") {
                  const maybeCb = this.insert(ctx, op);
                  if (maybeCb) {
                    pendingCallbacks.push(maybeCb);
                  }
                } else {
                  const maybeCb = this.delete(ctx, op);
                  if (maybeCb) {
                    pendingCallbacks.push(maybeCb);
                  }
                }
              }
            }
            return pendingCallbacks;
          });
          __publicField(this, "update", (ctx, rowId, newRow, refCountDelta = 0, skipIfIdentical = false) => {
            const existingEntry = this.rows.get(rowId);
            if (!existingEntry) {
              stdbLogger(
                "error",
                `Updating a row that was not present in the cache. Table: ${this.tableDef.sourceName}, RowId: ${rowId}`
              );
              return void 0;
            }
            const [oldRow, previousCount] = existingEntry;
            const refCount = Math.max(1, previousCount + refCountDelta);
            if (previousCount + refCountDelta <= 0) {
              stdbLogger(
                "error",
                `Negative reference count for in table ${this.tableDef.sourceName} row ${rowId} (${previousCount} + ${refCountDelta})`
              );
              return void 0;
            }
            __privateMethod(this, _TableCacheImpl_instances, setRow_fn).call(this, rowId, newRow, refCount);
            if (skipIfIdentical && deepEqual(oldRow, newRow)) {
              return void 0;
            }
            if (previousCount === 0) {
              stdbLogger(
                "error",
                `Updating a row id in table ${this.tableDef.sourceName} which was not present in the cache (rowId: ${rowId})`
              );
              return {
                type: "insert",
                table: this.tableDef.sourceName,
                cb: () => {
                  this.emitter.emit("insert", ctx, newRow);
                }
              };
            }
            return {
              type: "update",
              table: this.tableDef.sourceName,
              cb: () => {
                this.emitter.emit("update", ctx, oldRow, newRow);
              }
            };
          });
          __publicField(this, "insert", (ctx, operation, count = 1) => {
            const [existingRow, previousCount] = this.rows.get(operation.rowId) || [
              operation.row,
              0
            ];
            if (previousCount === 0) {
              __privateMethod(this, _TableCacheImpl_instances, setRow_fn).call(this, operation.rowId, operation.row, count);
              return {
                type: "insert",
                table: this.tableDef.sourceName,
                cb: () => {
                  this.emitter.emit("insert", ctx, operation.row);
                }
              };
            }
            this.rows.set(operation.rowId, [existingRow, previousCount + count]);
            return void 0;
          });
          __publicField(this, "delete", (ctx, operation, count = 1) => {
            const [existingRow, previousCount] = this.rows.get(operation.rowId) || [
              operation.row,
              0
            ];
            if (previousCount === 0) {
              stdbLogger("warn", "Deleting a row that was not present in the cache");
              return void 0;
            }
            if (previousCount <= count) {
              __privateMethod(this, _TableCacheImpl_instances, deleteRow_fn).call(this, operation.rowId);
              return {
                type: "delete",
                table: this.tableDef.sourceName,
                cb: () => {
                  this.emitter.emit("delete", ctx, operation.row);
                }
              };
            }
            this.rows.set(operation.rowId, [existingRow, previousCount - count]);
            return void 0;
          });
          /**
           * Register a callback for when a row is newly inserted into the database.
           *
           * ```ts
           * ctx.db.user.onInsert((reducerEvent, user) => {
           *   if (reducerEvent) {
           *      console.log("New user on reducer", reducerEvent, user);
           *   } else {
           *      console.log("New user received during subscription update on insert", user);
           *  }
           * });
           * ```
           *
           * @param cb Callback to be called when a new row is inserted
           */
          __publicField(this, "onInsert", (cb) => {
            this.emitter.on("insert", cb);
          });
          /**
           * Register a callback for when a row is deleted from the database.
           *
           * ```ts
           * ctx.db.user.onDelete((reducerEvent, user) => {
           *   if (reducerEvent) {
           *      console.log("Deleted user on reducer", reducerEvent, user);
           *   } else {
           *      console.log("Deleted user received during subscription update on update", user);
           *  }
           * });
           * ```
           *
           * @param cb Callback to be called when a new row is inserted
           */
          __publicField(this, "onDelete", (cb) => {
            this.emitter.on("delete", cb);
          });
          /**
           * Register a callback for when a row is updated into the database.
           *
           * ```ts
           * ctx.db.user.onInsert((reducerEvent, oldUser, user) => {
           *   if (reducerEvent) {
           *      console.log("Updated user on reducer", reducerEvent, user);
           *   } else {
           *      console.log("Updated user received during subscription update on delete", user);
           *  }
           * });
           * ```
           *
           * @param cb Callback to be called when a new row is inserted
           */
          __publicField(this, "onUpdate", (cb) => {
            this.emitter.on("update", cb);
          });
          /**
           * Remove a callback for when a row is newly inserted into the database.
           *
           * @param cb Callback to be removed
           */
          __publicField(this, "removeOnInsert", (cb) => {
            this.emitter.off("insert", cb);
          });
          /**
           * Remove a callback for when a row is deleted from the database.
           *
           * @param cb Callback to be removed
           */
          __publicField(this, "removeOnDelete", (cb) => {
            this.emitter.off("delete", cb);
          });
          /**
           * Remove a callback for when a row is updated into the database.
           *
           * @param cb Callback to be removed
           */
          __publicField(this, "removeOnUpdate", (cb) => {
            this.emitter.off("update", cb);
          });
          this.tableDef = tableDef;
          this.rows = /* @__PURE__ */ new Map();
          this.emitter = new EventEmitter();
          this.hasPrimaryKey = Object.values(this.tableDef.columns).some(
            (col) => col.columnMetadata.isPrimaryKey === true
          );
          for (const idxDef of this.tableDef.resolvedIndexes) {
            const index = __privateMethod(this, _TableCacheImpl_instances, makeReadonlyIndex_fn).call(this, this.tableDef, idxDef);
            this[idxDef.name] = index;
          }
        }
        /**
         * @returns number of rows in the table
         */
        count() {
          return BigInt(this.rows.size);
        }
        /**
         * @returns The values of the rows in the table
         */
        iter() {
          function* generator(rows) {
            for (const [row] of rows.values()) {
              yield row;
            }
          }
          return generator(this.rows);
        }
        /**
         * Allows iteration over the rows in the table
         * @returns An iterator over the rows in the table
         */
        [Symbol.iterator]() {
          return this.iter();
        }
      }, _indexes = new WeakMap(), _TableCacheImpl_instances = new WeakSet(), makeReadonlyIndex_fn = function(tableDef, idx) {
        if (idx.algorithm !== "btree") {
          throw new Error("Only btree indexes are supported in TableCacheImpl");
        }
        const columns = idx.columns;
        const keyFns = columns.map((c) => {
          const ty = tableDef.columns[c].typeBuilder.algebraicType;
          return (value) => AlgebraicType.intoMapKey(ty, value);
        });
        const getCol = (row, i) => row[columns[i]];
        const root = newIndexNode();
        const lookup = (prefix) => {
          let node = root;
          for (let i = 0; i < prefix.length && node; i++) {
            node = node.children.get(keyFns[i](prefix[i]));
          }
          return node;
        };
        __privateGet(this, _indexes).push({
          add: (rowId, row) => {
            let node = root;
            for (let i = 0; i < columns.length; i++) {
              const key = keyFns[i](getCol(row, i));
              let child = node.children.get(key);
              if (!child) {
                child = newIndexNode();
                node.children.set(key, child);
              }
              child.rows.set(rowId, row);
              node = child;
            }
          },
          remove: (rowId, row) => {
            let node = root;
            for (let i = 0; i < columns.length; i++) {
              const key = keyFns[i](getCol(row, i));
              const child = node.children.get(key);
              if (!child) return;
              child.rows.delete(rowId);
              if (child.rows.size === 0) {
                node.children.delete(key);
                return;
              }
              node = child;
            }
          }
        });
        const isUnique = tableDef.constraints.some((constraint) => {
          if (constraint.constraint !== "unique") {
            return false;
          }
          return deepEqual(constraint.columns, idx.columns);
        });
        const self = this;
        if (isUnique) {
          const impl = {
            find: (colVal) => {
              const node = lookup(Array.isArray(colVal) ? colVal : [colVal]);
              return node?.rows.values().next().value ?? null;
            }
          };
          return impl;
        } else {
          const impl = {
            // The server’s ranged scan fixes all prefix cols to equality and applies
            // the bound only to the *last* provided term. We mirror that.
            *filter(range) {
              const arr = Array.isArray(range) ? range : [range];
              const last = arr[arr.length - 1];
              if (!isRange(last)) {
                const node = lookup(arr);
                if (node) yield* node.rows.values();
                return;
              }
              const candidates = arr.length === 1 ? self.iter() : lookup(arr.slice(0, -1))?.rows.values() ?? [];
              for (const row of candidates) {
                if (inRange(getCol(row, arr.length - 1), last)) yield row;
              }
            }
          };
          return impl;
        }
      }, setRow_fn = function(rowId, row, refCount) {
        const existing = this.rows.get(rowId);
        if (existing) {
          for (const index of __privateGet(this, _indexes)) index.remove(rowId, existing[0]);
        }
        this.rows.set(rowId, [row, refCount]);
        for (const index of __privateGet(this, _indexes)) index.add(rowId, row);
      }, deleteRow_fn = function(rowId) {
        const existing = this.rows.get(rowId);
        if (!existing) return;
        for (const index of __privateGet(this, _indexes)) index.remove(rowId, existing[0]);
        this.rows.delete(rowId);
      }, _a9);
      TableMap = class {
        constructor() {
          __publicField(this, "map", /* @__PURE__ */ new Map());
        }
        get(key) {
          return this.map.get(key);
        }
        set(key, value) {
          this.map.set(key, value);
          return this;
        }
        has(key) {
          return this.map.has(key);
        }
        delete(key) {
          return this.map.delete(key);
        }
        // optional: iteration stays broadly typed (cannot express per-key relation here)
        keys() {
          return this.map.keys();
        }
        values() {
          return this.map.values();
        }
        entries() {
          return this.map.entries();
        }
        [Symbol.iterator]() {
          return this.entries();
        }
      };
      ClientCache = class {
        constructor() {
          /**
           * The tables in the database.
           */
          __publicField(this, "tables", new TableMap());
        }
        /**
         * Returns the table with the given name.
         * - If SchemaDef is a concrete schema, `name` is constrained to known table names,
         *   and the return type matches that table.
         * - If SchemaDef is undefined, `name` is string and the return type is untyped.
         */
        getTable(name) {
          const table2 = this.tables.get(name);
          if (!table2) {
            console.error(
              "The table has not been registered for this client. Please register the table before using it. If you have registered global tables using the SpacetimeDBClient.registerTables() or `registerTable()` method, please make sure that is executed first!"
            );
            throw new Error(`Table ${String(name)} does not exist`);
          }
          return table2;
        }
        /**
         * Returns the table with the given name, creating it if needed.
         * - Typed mode: `tableTypeInfo.tableName` is constrained to known names and
         *   the return type matches that table.
         * - Untyped mode: accepts any string and returns an untyped TableCache.
         */
        getOrCreateTable(tableDef) {
          const name = tableDef.accessorName;
          const table2 = this.tables.get(name);
          if (table2) {
            return table2;
          }
          const newTable = new TableCacheImpl(
            tableDef
          );
          this.tables.set(name, newTable);
          return newTable;
        }
      };
      SemanticVersion = class _SemanticVersion {
        constructor(major, minor, patch, preRelease = null, buildInfo = null) {
          __publicField(this, "major");
          __publicField(this, "minor");
          __publicField(this, "patch");
          __publicField(this, "preRelease");
          __publicField(this, "buildInfo");
          this.major = major;
          this.minor = minor;
          this.patch = patch;
          this.preRelease = preRelease;
          this.buildInfo = buildInfo;
        }
        toString() {
          let versionString = `${this.major}.${this.minor}.${this.patch}`;
          if (this.preRelease) {
            versionString += `-${this.preRelease.join(".")}`;
          }
          if (this.buildInfo) {
            versionString += `+${this.buildInfo}`;
          }
          return versionString;
        }
        compare(other) {
          if (this.major !== other.major) {
            return this.major - other.major;
          }
          if (this.minor !== other.minor) {
            return this.minor - other.minor;
          }
          if (this.patch !== other.patch) {
            return this.patch - other.patch;
          }
          if (this.preRelease && other.preRelease) {
            return comparePreReleases(this.preRelease, other.preRelease);
          }
          if (this.preRelease) {
            return -1;
          }
          if (other.preRelease) {
            return -1;
          }
          return 0;
        }
        clone() {
          return new _SemanticVersion(
            this.major,
            this.minor,
            this.patch,
            this.preRelease ? [...this.preRelease] : null,
            this.buildInfo
          );
        }
        static parseVersionString(version) {
          const regex = /^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(?:-([\da-zA-Z-]+(?:\.[\da-zA-Z-]+)*))?(?:\+([\da-zA-Z-]+(?:\.[\da-zA-Z-]+)*))?$/;
          const match = version.match(regex);
          if (!match) {
            throw new Error(`Invalid version string: ${version}`);
          }
          const major = parseInt(match[1], 10);
          const minor = parseInt(match[2], 10);
          const patch = parseInt(match[3], 10);
          const preRelease = match[4] ? match[4].split(".").map((id) => isNaN(Number(id)) ? id : Number(id)) : null;
          const buildInfo = match[5] || null;
          return new _SemanticVersion(major, minor, patch, preRelease, buildInfo);
        }
      };
      _MINIMUM_CLI_VERSION = new SemanticVersion(
        1,
        4,
        0
      );
      WebSocketTokenError = class extends Error {
        constructor(status, statusText) {
          super(`Failed to verify token: ${status} ${statusText}`);
          this.status = status;
          this.name = "WebSocketTokenError";
        }
      };
      WebsocketDecompressAdapter = (_a10 = class {
        constructor(ws) {
          __privateAdd(this, __WebsocketDecompressAdapter_instances);
          __privateAdd(this, _ws);
          __privateSet(this, _ws, ws);
        }
        get protocol() {
          return __privateGet(this, _ws).protocol;
        }
        get readyState() {
          return __privateGet(this, _ws).readyState;
        }
        set onclose(handler) {
          __privateGet(this, _ws).onclose = handler;
        }
        set onopen(handler) {
          __privateGet(this, _ws).onopen = handler;
        }
        set onmessage(handler) {
          let tail = Promise.resolve();
          __privateGet(this, _ws).onmessage = async (msg) => {
            const pending = __privateMethod(this, __WebsocketDecompressAdapter_instances, decompress_fn).call(this, new Uint8Array(msg.data));
            pending.catch(() => {
            });
            const previous = tail;
            let release;
            tail = new Promise((resolve) => {
              release = resolve;
            });
            try {
              await previous;
              let data;
              try {
                data = await pending;
              } catch (e) {
                console.error(
                  "[SpacetimeDB] WebSocket decompress failed, closing socket:",
                  e
                );
                __privateGet(this, _ws).close();
                return;
              }
              handler({ data });
            } finally {
              release();
            }
          };
        }
        set onerror(handler) {
          __privateGet(this, _ws).onerror = handler;
        }
        send(msg) {
          __privateGet(this, _ws).send(msg);
        }
        close() {
          __privateGet(this, _ws).close();
        }
        static async openWebSocket(args) {
          return new _a10(await openWebSocket(args));
        }
      }, _ws = new WeakMap(), __WebsocketDecompressAdapter_instances = new WeakSet(), decompress_fn = async function(buffer) {
        const tag = buffer[0];
        const data = buffer.subarray(1);
        switch (tag) {
          case 0:
            return data;
          case 1:
            return await decompress(data, "brotli");
          case 2:
            return await decompress(data, "gzip");
          default:
            throw new Error(
              "Unexpected Compression Algorithm. Please use `gzip` or `none`"
            );
        }
      }, _a10);
      DbConnectionBuilder = (_a11 = class {
        /**
         * Creates a new `DbConnectionBuilder` database client and set the initial parameters.
         *
         * Users are not expected to call this constructor directly. Instead, use the static method `DbConnection.builder()`.
         *
         * @param remoteModule The remote module to use to connect to the SpacetimeDB server.
         * @param dbConnectionConstructor The constructor to use to create a new `DbConnection`.
         */
        constructor(remoteModule, dbConnectionCtor) {
          __privateAdd(this, _uri);
          __privateAdd(this, _nameOrAddress);
          __privateAdd(this, _identity);
          __privateAdd(this, _token);
          __privateAdd(this, _emitter, new EventEmitter());
          __privateAdd(this, _compression, "gzip");
          __privateAdd(this, _lightMode, false);
          __privateAdd(this, _confirmedReads);
          __privateAdd(this, _automaticReconnect, false);
          __privateAdd(this, _reconnectPolicy);
          __privateAdd(this, _tokenProvider);
          __privateAdd(this, _createWSFn);
          this.remoteModule = remoteModule;
          this.dbConnectionCtor = dbConnectionCtor;
          __privateSet(this, _createWSFn, WebsocketDecompressAdapter.openWebSocket);
        }
        /**
         * Set the URI of the SpacetimeDB server to connect to.
         *
         * @param uri The URI of the SpacetimeDB server to connect to.
         *
         **/
        withUri(uri) {
          __privateSet(this, _uri, new URL(uri));
          return this;
        }
        /**
         * Set the name or Identity of the remote database to connect to.
         *
         * @param nameOrAddress
         *
         * @returns The `DbConnectionBuilder` instance.
         */
        withDatabaseName(nameOrAddress) {
          __privateSet(this, _nameOrAddress, nameOrAddress);
          return this;
        }
        /**
         * Set the identity of the client to connect to the database.
         *
         * @param token The credentials to use to authenticate with SpacetimeDB. This
         * is optional. You can store the token returned by the `onConnect` callback
         * to use in future connections.
         *
         * @returns The `DbConnectionBuilder` instance.
         */
        withToken(token) {
          __privateSet(this, _token, token);
          return this;
        }
        withWSFn(createWSFn) {
          __privateSet(this, _createWSFn, createWSFn);
          return this;
        }
        /**
         * Set the compression algorithm to use for the connection.
         *
         * @param compression The compression algorithm to use for the connection.
         */
        withCompression(compression) {
          if (compression === "brotli") {
            try {
              new DecompressionStream("brotli");
            } catch (e) {
              throw new TypeError(
                `Brotli compression is not supported by the runtime. Please choose a different compression method.`,
                { cause: e }
              );
            }
          }
          __privateSet(this, _compression, compression);
          return this;
        }
        /**
         * Sets the connection to operate in light mode.
         *
         * Light mode is a mode that reduces the amount of data sent over the network.
         *
         * @param lightMode The light mode for the connection.
         */
        withLightMode(lightMode) {
          __privateSet(this, _lightMode, lightMode);
          return this;
        }
        /**
         * Sets the connection to use confirmed reads.
         *
         * When enabled, the server will send query results only after they are
         * confirmed to be durable.
         *
         * What durable means depends on the server configuration: a single node
         * server may consider a transaction durable once it is `fsync`'ed to disk,
         * whereas a cluster may require that some number of replicas have
         * acknowledge that they have stored the transactions.
         *
         * Note that enabling confirmed reads will increase the latency between a
         * reducer call and the corresponding subscription update arriving at the
         * client.
         *
         * If this method is not called, not preference is sent to the server, and
         * the server will choose the default.
         *
         * @param confirmedReads `true` to enable confirmed reads, `false` to disable.
         */
        withConfirmedReads(confirmedReads) {
          __privateSet(this, _confirmedReads, confirmedReads);
          return this;
        }
        /**
         * Reconnect after an established connection drops, preserving handles and callbacks.
         * Retries use exponential backoff from `minDelayMs` (default 1 s) up to
         * `maxDelayMs` (default 30 s) until disconnect() or a terminal failure.
         * Values below the 500 ms and 1 s floors are raised with a warning, so
         * that retrying clients cannot overwhelm the database.
         * Initial connection failures are not retried. Lifecycle callbacks report
         * the next attempt and delay, or undefined when no retry is scheduled.
         */
        withAutomaticReconnect(options) {
          __privateSet(this, _automaticReconnect, true);
          if (options) {
            __privateSet(this, _reconnectPolicy, resolveReconnectPolicy(options));
          }
          return this;
        }
        /**
         * Refresh the retained token before reconnecting when it is near expiry or
         * rejected. The provider must return a token for the same identity.
         */
        withTokenProvider(provider) {
          __privateSet(this, _tokenProvider, provider);
          return this;
        }
        /**
         * Register a callback for the first successful connection to the database.
         * Automatic reconnects invoke {@link DbConnectionBuilder.onAutomaticReconnect} instead.
         *
         * @param identity A unique identifier for a client connected to a database.
         * @param token The credentials to use to authenticate with SpacetimeDB.
         *
         * @returns The `DbConnectionBuilder` instance.
         *
         * The callback will be invoked with the `Identity` and private authentication `token` provided by the database to identify this connection.
         *
         * If credentials were supplied to connect, those passed to the callback will be equivalent to the ones used to connect.
         *
         * If the initial connection was anonymous, a new set of credentials will be generated by the database to identify this user.
         *
         * The credentials passed to the callback can be saved and used to authenticate the same user in future connections.
         *
         * @example
         *
         * ```ts
         * DbConnection.builder().onConnect((ctx, identity, token) => {
         *  console.log("Connected to SpacetimeDB with identity:", identity.toHexString());
         * });
         * ```
         */
        onConnect(callback) {
          __privateGet(this, _emitter).on("connect", callback);
          return this;
        }
        /**
         * Register a callback for each successful automatic reconnect after the
         * initial connection. Receives the current identity and authentication token.
         * Runs before subscription replay; use subscription `onApplied` callbacks
         * to observe refreshed data.
         */
        onAutomaticReconnect(callback) {
          __privateGet(this, _emitter).on("automaticReconnect", callback);
          return this;
        }
        /**
         * Register a callback to be invoked upon an error.
         *
         * @example
         *
         * ```ts
         * DbConnection.builder().onConnectError((ctx, error) => {
         *   console.log("Error connecting to SpacetimeDB:", error);
         * });
         * ```
         *
         * With {@link DbConnectionBuilder.withAutomaticReconnect} enabled, this
         * callback also reports each failed reconnect attempt:
         * `nextReconnectAttempt` is the number of the upcoming attempt and
         * `nextReconnectDelayMs` the wait before it. Both are `undefined` when the
         * SDK will not retry, as for a failed initial connection.
         */
        onConnectError(callback) {
          __privateGet(this, _emitter).on("connectError", callback);
          return this;
        }
        /**
         * Registers a callback to run when a {@link DbConnection} whose connection initially succeeded
         * is disconnected, either after a {@link DbConnection.disconnect()} call or due to an error.
         *
         * If the connection ended because of an error, the error is passed to the callback.
         *
         * The `callback` will be installed on the `DbConnection` created by `build`
         * before initiating the connection, ensuring there's no opportunity for the disconnect to happen
         * before the callback is installed.
         *
         * Note that this does not trigger if `build` fails
         * or in cases where {@link DbConnectionBuilder.onConnectError} would trigger.
         * This callback only triggers if the connection closes after `build` returns successfully
         * and {@link DbConnectionBuilder.onConnect} is invoked, i.e., after the initial connection
         * message is received.
         *
         * To simplify SDK implementation, at most one such callback can be registered.
         * Calling `onDisconnect` on the same `DbConnectionBuilder` multiple times throws an error.
         *
         * Unlike callbacks registered via {@link DbConnection},
         * no mechanism is provided to unregister the provided callback.
         * This is a concession to ergonomics; there's no clean place to return a `CallbackId` from this method
         * or from `build`.
         *
         * With {@link DbConnectionBuilder.withAutomaticReconnect} enabled, this
         * callback also reports connections lost mid-session, and the SDK keeps
         * reconnecting afterwards: `nextReconnectAttempt` is the number of the
         * upcoming attempt and `nextReconnectDelayMs` the wait before it. Both are
         * `undefined` when the SDK will not retry, which is always the case without
         * automatic reconnection.
         *
         * @param {function(error?: Error): void} callback - The callback to invoke upon disconnection.
         * @throws {Error} Throws an error if called multiple times on the same `DbConnectionBuilder`.
         */
        onDisconnect(callback) {
          __privateGet(this, _emitter).on("disconnect", callback);
          return this;
        }
        getUri() {
          return __privateGet(this, _uri)?.toString() ?? "";
        }
        getModuleName() {
          return __privateGet(this, _nameOrAddress) ?? "";
        }
        /**
         * Builds a new `DbConnection` with the parameters set on this `DbConnectionBuilder` and attempts to connect to the SpacetimeDB server.
         *
         * @returns A new `DbConnection` with the parameters set on this `DbConnectionBuilder`.
         *
         * @example
         *
         * ```ts
         * const host = "http://localhost:3000";
         * const name_or_address = "database_name"
         * const auth_token = undefined;
         * DbConnection.builder().withUri(host).withDatabaseName(name_or_address).withToken(auth_token).build();
         * ```
         */
        build() {
          if (!__privateGet(this, _uri)) {
            throw new Error("URI is required to connect to SpacetimeDB");
          }
          if (!__privateGet(this, _nameOrAddress)) {
            throw new Error(
              "Database name or address is required to connect to SpacetimeDB"
            );
          }
          ensureMinimumVersionOrThrow(this.remoteModule.versionInfo?.cliVersion);
          return this.dbConnectionCtor({
            uri: __privateGet(this, _uri),
            nameOrAddress: __privateGet(this, _nameOrAddress),
            identity: __privateGet(this, _identity),
            token: __privateGet(this, _token),
            emitter: __privateGet(this, _emitter),
            compression: __privateGet(this, _compression),
            lightMode: __privateGet(this, _lightMode),
            confirmedReads: __privateGet(this, _confirmedReads),
            createWSFn: __privateGet(this, _createWSFn),
            remoteModule: this.remoteModule,
            automaticReconnect: __privateGet(this, _automaticReconnect),
            reconnectPolicy: __privateGet(this, _reconnectPolicy),
            tokenProvider: __privateGet(this, _tokenProvider)
          });
        }
      }, _uri = new WeakMap(), _nameOrAddress = new WeakMap(), _identity = new WeakMap(), _token = new WeakMap(), _emitter = new WeakMap(), _compression = new WeakMap(), _lightMode = new WeakMap(), _confirmedReads = new WeakMap(), _automaticReconnect = new WeakMap(), _reconnectPolicy = new WeakMap(), _tokenProvider = new WeakMap(), _createWSFn = new WeakMap(), _a11);
      INTERNAL_REMOTE_MODULE = /* @__PURE__ */ Symbol("INTERNAL_REMOTE_MODULE");
      SubscriptionBuilderImpl = (_a12 = class {
        constructor(db) {
          __privateAdd(this, _onApplied);
          __privateAdd(this, _onError);
          this.db = db;
        }
        /**
         * Registers `callback` to run when this query is successfully added to our subscribed set,
         * I.e. when its `SubscriptionApplied` message is received.
         *
         * The database state exposed via the `&EventContext` argument
         * includes all the rows added to the client cache as a result of the new subscription.
         *
         * The event in the `&EventContext` argument is `Event::SubscribeApplied`.
         *
         * Multiple `on_applied` callbacks for the same query may coexist.
         * No mechanism for un-registering `on_applied` callbacks is exposed.
         *
         * @param cb - Callback to run when the subscription is applied.
         * @returns The current `SubscriptionBuilder` instance.
         */
        onApplied(cb) {
          __privateSet(this, _onApplied, cb);
          return this;
        }
        /**
         * Registers `callback` to run when this query either:
         * - Fails to be added to our subscribed set.
         * - Is unexpectedly removed from our subscribed set.
         *
         * If the subscription had previously started and has been unexpectedly removed,
         * the database state exposed via the `&EventContext` argument contains no rows
         * from any subscriptions removed within the same error event.
         * As proposed, it must therefore contain no rows.
         *
         * The event in the `&EventContext` argument is `Event::SubscribeError`,
         * containing a dynamic error object with a human-readable description of the error
         * for diagnostic purposes.
         *
         * Multiple `on_error` callbacks for the same query may coexist.
         * No mechanism for un-registering `on_error` callbacks is exposed.
         *
         * @param cb - Callback to run when there is an error in subscription.
         * @returns The current `SubscriptionBuilder` instance.
         */
        onError(cb) {
          __privateSet(this, _onError, cb);
          return this;
        }
        subscribe(query_sql) {
          let queries;
          if (typeof query_sql === "function") {
            const tables2 = this.db.getFromBuilder();
            const result = query_sql(tables2);
            queries = Array.isArray(result) ? result : [result];
          } else {
            queries = Array.isArray(query_sql) ? query_sql : [query_sql];
          }
          if (queries.length === 0) {
            throw new Error("Subscriptions must have at least one query");
          }
          const queryStrings = queries.map((q) => {
            if (typeof q === "string") return q;
            if (isRowTypedQuery(q)) return toSql(q);
            throw new Error("Subscriptions must be SQL strings or typed queries");
          });
          return new SubscriptionHandleImpl(
            this.db,
            queryStrings,
            __privateGet(this, _onApplied),
            __privateGet(this, _onError)
          );
        }
        /**
         * Subscribes to all rows from all tables.
         *
         * This method is intended as a convenience
         * for applications where client-side memory use and network bandwidth are not concerns.
         * Applications where these resources are a constraint
         * should register more precise queries via `subscribe`
         * in order to replicate only the subset of data which the client needs to function.
         *
         * This method should not be combined with `subscribe` on the same `DbConnection`.
         * A connection may either `subscribe` to particular queries,
         * or `subscribeToAllTables`, but not both.
         * Attempting to call `subscribe`
         * on a `DbConnection` that has previously used `subscribeToAllTables`,
         * or vice versa, may misbehave in any number of ways,
         * including dropping subscriptions, corrupting the client cache, or throwing errors.
         *
         * Views that take arguments are left out, as there are no arguments to pass them.
         */
        subscribeToAllTables() {
          const remoteModule = this.db[INTERNAL_REMOTE_MODULE]();
          const viewsWithArgs = new Set(remoteModule.viewsWithArgs);
          const queries = Object.values(remoteModule.tables).filter((table2) => !viewsWithArgs.has(table2.sourceName)).map((table2) => `SELECT * FROM ${table2.sourceName}`);
          this.subscribe(queries);
        }
      }, _onApplied = new WeakMap(), _onError = new WeakMap(), _a12);
      SubscriptionManager = class {
        constructor() {
          __publicField(this, "subscriptions", /* @__PURE__ */ new Map());
        }
      };
      SubscriptionHandleImpl = (_a13 = class {
        constructor(db, querySql, onApplied, onError) {
          __privateAdd(this, _querySetId);
          __privateAdd(this, _unsubscribeCalled, false);
          __privateAdd(this, _endedState, false);
          __privateAdd(this, _activeState, false);
          __privateAdd(this, _emitter2, new EventEmitter());
          this.db = db;
          __privateGet(this, _emitter2).on(
            "applied",
            (ctx) => {
              __privateSet(this, _activeState, true);
              if (onApplied) {
                onApplied(ctx);
              }
            }
          );
          __privateGet(this, _emitter2).on(
            "error",
            (ctx, error) => {
              __privateSet(this, _activeState, false);
              __privateSet(this, _endedState, true);
              if (onError) {
                onError(ctx, error);
              }
            }
          );
          __privateSet(this, _querySetId, this.db.registerSubscription(
            this,
            __privateGet(this, _emitter2),
            querySql
          ));
        }
        /** @internal Rebind the retained handle to its replayed query set. */
        rebindQuerySetId(querySetId) {
          __privateSet(this, _querySetId, querySetId);
        }
        /**
         * Consumes self and issues an `Unsubscribe` message,
         * removing this query from the client's set of subscribed queries.
         * It is only valid to call this method if `is_active()` is `true`.
         */
        unsubscribe() {
          if (__privateGet(this, _unsubscribeCalled)) {
            throw new Error("Unsubscribe has already been called");
          }
          __privateSet(this, _unsubscribeCalled, true);
          __privateGet(this, _emitter2).on(
            "end",
            (_ctx) => {
              __privateSet(this, _endedState, true);
              __privateSet(this, _activeState, false);
            }
          );
          this.db.unregisterSubscription(__privateGet(this, _querySetId));
        }
        /**
         * Unsubscribes and also registers a callback to run upon success.
         * I.e. when an `UnsubscribeApplied` message is received.
         *
         * If `Unsubscribe` returns an error,
         * or if the `on_error` callback(s) are invoked before this subscription would end normally,
         * the `on_end` callback is not invoked.
         *
         * @param onEnd - Callback to run upon successful unsubscribe.
         */
        unsubscribeThen(onEnd) {
          if (__privateGet(this, _endedState)) {
            throw new Error("Subscription has already ended");
          }
          if (__privateGet(this, _unsubscribeCalled)) {
            throw new Error("Unsubscribe has already been called");
          }
          __privateSet(this, _unsubscribeCalled, true);
          __privateGet(this, _emitter2).on(
            "end",
            (ctx) => {
              __privateSet(this, _endedState, true);
              __privateSet(this, _activeState, false);
              onEnd(ctx);
            }
          );
          this.db.unregisterSubscription(__privateGet(this, _querySetId));
        }
        /**
         * True if this `SubscriptionHandle` has ended,
         * either due to an error or a call to `unsubscribe`.
         *
         * This is initially false, and becomes true when either the `on_end` or `on_error` callback is invoked.
         * A subscription which has not yet been applied is not active, but is also not ended.
         */
        isEnded() {
          return __privateGet(this, _endedState);
        }
        /**
         * True if this `SubscriptionHandle` is active, meaning it has been successfully applied
         * and has not since ended, either due to an error or a complete `unsubscribe` request-response pair.
         *
         * This corresponds exactly to the interval bounded at the start by the `on_applied` callback
         * and at the end by either the `on_end` or `on_error` callback.
         */
        isActive() {
          return __privateGet(this, _activeState);
        }
      }, _querySetId = new WeakMap(), _unsubscribeCalled = new WeakMap(), _endedState = new WeakMap(), _activeState = new WeakMap(), _emitter2 = new WeakMap(), _a13);
      V2_WS_PROTOCOL = "v2.bsatn.spacetimedb";
      V3_WS_PROTOCOL = "v3.bsatn.spacetimedb";
      PREFERRED_WS_PROTOCOLS = [V3_WS_PROTOCOL, V2_WS_PROTOCOL];
      EMPTY_V3_PAYLOAD_ERR = "v3 websocket payloads must contain at least one message";
      RECONNECT_INITIAL_DELAY_MS = 1e3;
      RECONNECT_MAX_DELAY_MS = 3e4;
      RECONNECT_JITTER = 0.5;
      RECONNECT_MIN_DELAY_FLOOR_MS = 500;
      RECONNECT_MAX_DELAY_FLOOR_MS = 1e3;
      DEFAULT_RECONNECT_POLICY = {
        minDelayMs: RECONNECT_INITIAL_DELAY_MS,
        maxDelayMs: RECONNECT_MAX_DELAY_MS
      };
      TOKEN_REFRESH_MARGIN_FRACTION = 0.05;
      TOKEN_REFRESH_MIN_MARGIN_MS = 3e4;
      WebSocketProtocolError = class extends Error {
      };
      SESSION_BUSY_CLOSE_CODE = 4e3;
      TEXT_ENCODER = new TextEncoder();
      CLIENT_MESSAGE_CALL_REDUCER_TAG = getClientMessageVariantTag("CallReducer");
      CLIENT_MESSAGE_CALL_PROCEDURE_TAG = getClientMessageVariantTag("CallProcedure");
      MAX_V3_OUTBOUND_FRAME_BYTES = 256 * 1024;
      WS_READY_STATE_CLOSING = 2;
      WS_READY_STATE_CLOSED = 3;
      DbConnectionImpl2 = (_a14 = class {
        constructor({
          uri,
          nameOrAddress,
          identity,
          token,
          emitter,
          remoteModule,
          createWSFn,
          compression,
          lightMode,
          confirmedReads,
          automaticReconnect,
          tokenProvider,
          reconnectPolicy
        }) {
          __privateAdd(this, _DbConnectionImpl2_instances);
          /**
           * Whether or not the connection is active.
           */
          __publicField(this, "isActive", false);
          /**
           * Whether `disconnect()` has been called on this connection.
           * Once requested, the connection will not be reused: managed environments
           * (such as the React `SpacetimeDBProvider`) use this to avoid reconnecting
           * after an intentional disconnect.
           */
          __publicField(this, "isDisconnectRequested", false);
          /**
           * The websocket error that ended an established connection, if any,
           * normalized to `Error`. Passed to the `disconnect` emit so `onDisconnect`
           * callbacks receive the documented `error?: Error` shape.
           */
          __privateAdd(this, _connectionError);
          /**
           * This connection's public identity.
           */
          __publicField(this, "identity");
          /**
           * This connection's private authentication token.
           */
          __publicField(this, "token");
          /**
           * The accessor field to access the tables in the database and associated
           * callback functions.
           */
          __publicField(this, "db");
          /**
           * The accessor field to access the reducers in the database.
           */
          __publicField(this, "reducers");
          /**
           * The accessor field to access the procedures in the database.
           */
          __publicField(this, "procedures");
          /**
           * The `ConnectionId` of the connection to to the database.
           */
          __publicField(this, "connectionId", ConnectionId.random());
          __privateAdd(this, _connectionIdHex, this.connectionId.toHexString());
          // Stable across sockets; each attempt still gets a fresh ConnectionId.
          __privateAdd(this, _sessionIdHex, ConnectionId.random().toHexString());
          __privateAdd(this, _automaticReconnect2);
          __privateAdd(this, _reconnectPolicy2);
          __privateAdd(this, _tokenProvider2);
          __privateAdd(this, _wsBaseUrl);
          __privateAdd(this, _nameOrAddress2);
          __privateAdd(this, _createWSFn2);
          __privateAdd(this, _compression2);
          __privateAdd(this, _lightMode2);
          __privateAdd(this, _confirmedReads2);
          // Invalidates events and asynchronous work from discarded sockets.
          __privateAdd(this, _socketGeneration, 0);
          __privateAdd(this, _hasEverConnected, false);
          __privateAdd(this, _connectionEnded, false);
          __privateAdd(this, _reconnectAttempt, 0);
          __privateAdd(this, _reconnectTimer);
          __privateAdd(this, _forceTokenRefresh, false);
          __privateAdd(this, _usedFreshToken, false);
          __privateAdd(this, _livenessCleanup);
          __privateAdd(this, _pendingReplay);
          __privateAdd(this, _preparingReplay, false);
          __privateAdd(this, _socketEstablished, false);
          // These fields are meant to be strictly private.
          __privateAdd(this, _queryId, 0);
          __privateAdd(this, _requestId, 0);
          __privateAdd(this, _eventId, 0);
          __privateAdd(this, _emitter3);
          __privateAdd(this, _inboundQueue, []);
          __privateAdd(this, _inboundQueueOffset, 0);
          __privateAdd(this, _isDrainingInboundQueue, false);
          __privateAdd(this, _outboundQueue, []);
          __privateAdd(this, _isOutboundFlushScheduled, false);
          __privateAdd(this, _negotiatedWsProtocol, V2_WS_PROTOCOL);
          __privateAdd(this, _subscriptionManager, new SubscriptionManager());
          __privateAdd(this, _remoteModule);
          __privateAdd(this, _reducerCallbacks, /* @__PURE__ */ new Map());
          __privateAdd(this, _reducerCallInfo, /* @__PURE__ */ new Map());
          __privateAdd(this, _procedureCallbacks, /* @__PURE__ */ new Map());
          /**
           * Reject pending reducer and procedure calls when the socket drops.
           */
          __privateAdd(this, _pendingCallRejecters, /* @__PURE__ */ new Map());
          __privateAdd(this, _rowDeserializers);
          __privateAdd(this, _rowIdMetadata);
          __privateAdd(this, _reducerArgsSerializers);
          __privateAdd(this, _procedureSerializers);
          __privateAdd(this, _reducerNameBytes);
          __privateAdd(this, _procedureNameBytes);
          __privateAdd(this, _sourceNameToTableDef);
          __privateAdd(this, _messageReader, new BinaryReader(new Uint8Array()));
          __privateAdd(this, _rowListReader, new BinaryReader(new Uint8Array()));
          __privateAdd(this, _clientFrameEncoder, new BinaryWriter(1024));
          __privateAdd(this, _boundSubscriptionBuilder);
          __privateAdd(this, _boundDisconnect);
          // These fields are not part of the public API, but in a pinch you
          // could use JavaScript to access them by bypassing TypeScript's
          // private fields.
          // We use them in testing.
          __publicField(this, "clientCache");
          __publicField(this, "ws");
          __publicField(this, "wsPromise");
          __privateAdd(this, _getNextQueryId, () => {
            const queryId = __privateGet(this, _queryId);
            __privateSet(this, _queryId, __privateGet(this, _queryId) + 1);
            return queryId;
          });
          __privateAdd(this, _getNextRequestId, () => __privateWrapper(this, _requestId)._++);
          // NOTE: This is very important!!! This is the actual function that
          // gets called when you call `connection.subscriptionBuilder()`.
          // The `subscriptionBuilder` function which is generated, just shadows
          // this function in the type system, but not the actual implementation!
          // Do not remove this function, or shoot yourself in the foot please.
          // It's not clear what would be a better way to do this at this exact
          // moment.
          __publicField(this, "subscriptionBuilder", () => {
            return new SubscriptionBuilderImpl(this);
          });
          __privateAdd(this, _reducerArgsEncoder, new BinaryWriter(1024));
          __privateAdd(this, _clientMessageEncoder, new BinaryWriter(1024));
          stdbLogger("info", "Connecting to SpacetimeDB WS...");
          const url = new URL(uri.toString());
          if (!/^wss?:/.test(uri.protocol)) {
            url.protocol = url.protocol === "https:" ? "wss:" : "ws:";
          }
          this.identity = identity;
          this.token = token;
          __privateSet(this, _remoteModule, remoteModule);
          __privateSet(this, _emitter3, emitter);
          __privateSet(this, _boundSubscriptionBuilder, this.subscriptionBuilder.bind(this));
          __privateSet(this, _boundDisconnect, this.disconnect.bind(this));
          __privateSet(this, _rowDeserializers, /* @__PURE__ */ Object.create(null));
          __privateSet(this, _rowIdMetadata, /* @__PURE__ */ Object.create(null));
          __privateSet(this, _sourceNameToTableDef, /* @__PURE__ */ Object.create(null));
          for (const table2 of Object.values(remoteModule.tables)) {
            __privateGet(this, _rowDeserializers)[table2.sourceName] = ProductType.makeDeserializer(
              table2.rowType
            );
            __privateGet(this, _sourceNameToTableDef)[table2.sourceName] = table2;
            const primaryKeyColumn = Object.entries(table2.columns).find(
              ([, column]) => column.columnMetadata.isPrimaryKey
            );
            __privateGet(this, _rowIdMetadata)[table2.sourceName] = primaryKeyColumn ? {
              primaryKeyColName: primaryKeyColumn[0],
              primaryKeyColType: primaryKeyColumn[1].typeBuilder.algebraicType
            } : {};
          }
          __privateSet(this, _reducerArgsSerializers, /* @__PURE__ */ Object.create(null));
          __privateSet(this, _reducerNameBytes, /* @__PURE__ */ Object.create(null));
          for (const reducer of remoteModule.reducers) {
            __privateGet(this, _reducerArgsSerializers)[reducer.name] = {
              serialize: ProductType.makeSerializer(reducer.paramsType),
              deserialize: ProductType.makeDeserializer(reducer.paramsType)
            };
            __privateGet(this, _reducerNameBytes)[reducer.name] = TEXT_ENCODER.encode(reducer.name);
          }
          __privateSet(this, _procedureSerializers, /* @__PURE__ */ Object.create(null));
          __privateSet(this, _procedureNameBytes, /* @__PURE__ */ Object.create(null));
          for (const procedure of remoteModule.procedures) {
            __privateGet(this, _procedureSerializers)[procedure.name] = {
              serializeArgs: ProductType.makeSerializer(
                new ProductBuilder(procedure.params).algebraicType.value
              ),
              deserializeReturn: AlgebraicType.makeDeserializer(
                procedure.returnType.algebraicType
              )
            };
            __privateGet(this, _procedureNameBytes)[procedure.name] = TEXT_ENCODER.encode(
              procedure.name
            );
          }
          this.clientCache = new ClientCache();
          this.db = __privateMethod(this, _DbConnectionImpl2_instances, makeDbView_fn).call(this);
          this.reducers = __privateMethod(this, _DbConnectionImpl2_instances, makeReducers_fn).call(this, remoteModule);
          this.procedures = __privateMethod(this, _DbConnectionImpl2_instances, makeProcedures_fn).call(this, remoteModule);
          __privateSet(this, _automaticReconnect2, automaticReconnect ?? false);
          __privateSet(this, _preparingReplay, __privateGet(this, _automaticReconnect2));
          __privateSet(this, _reconnectPolicy2, reconnectPolicy ?? DEFAULT_RECONNECT_POLICY);
          __privateSet(this, _tokenProvider2, tokenProvider);
          __privateSet(this, _wsBaseUrl, url);
          __privateSet(this, _nameOrAddress2, nameOrAddress);
          __privateSet(this, _createWSFn2, createWSFn);
          __privateSet(this, _compression2, compression);
          __privateSet(this, _lightMode2, lightMode);
          __privateSet(this, _confirmedReads2, confirmedReads);
          this.wsPromise = __privateMethod(this, _DbConnectionImpl2_instances, openSocket_fn).call(this);
        }
        /**
         * Whether the underlying websocket has entered `CLOSING` (2) or `CLOSED`
         * (3). This becomes true even when the browser never delivered an
         * `onclose` event, for example if the socket was torn down while the tab was
         * frozen or the machine was asleep. The liveness listeners (see
         * {@link DbConnectionImpl.#installLivenessListeners}) use this to detect
         * such "zombie" sockets when the page resumes and to force a reconnect.
         *
         * Returns false while the socket is still `CONNECTING`/`OPEN`, or before
         * the socket has been created.
         */
        get isSocketClosed() {
          const ws = this.ws;
          if (!ws) {
            return false;
          }
          return ws.readyState === WS_READY_STATE_CLOSING || ws.readyState === WS_READY_STATE_CLOSED;
        }
        /** @internal */
        [INTERNAL_REMOTE_MODULE]() {
          return __privateGet(this, _remoteModule);
        }
        /** True while the SDK is between a lost connection and a completed reconnect. */
        get isReconnecting() {
          return __privateGet(this, _automaticReconnect2) && __privateGet(this, _hasEverConnected) && !this.isActive && !__privateGet(this, _connectionEnded);
        }
        getFromBuilder() {
          return makeFromBuilder(
            __privateGet(this, _remoteModule).tables
          );
        }
        registerSubscription(handle, handleEmitter, querySql) {
          const querySetId = __privateGet(this, _getNextQueryId).call(this);
          __privateGet(this, _subscriptionManager).subscriptions.set(querySetId, {
            handle,
            emitter: handleEmitter,
            // Retained so the subscription can be replayed after a reconnect.
            querySql: [...querySql]
          });
          if (!__privateGet(this, _preparingReplay)) __privateMethod(this, _DbConnectionImpl2_instances, sendSubscription_fn).call(this, querySetId, querySql);
          return querySetId;
        }
        unregisterSubscription(querySetId) {
          const entry = __privateGet(this, _subscriptionManager).subscriptions.get(querySetId);
          if (!entry) return;
          entry.unsubscribeRequested = true;
          if (__privateGet(this, _automaticReconnect2) && (!this.isActive || __privateGet(this, _preparingReplay))) {
            __privateMethod(this, _DbConnectionImpl2_instances, endSubscription_fn).call(this, querySetId);
            return;
          }
          const requestId = __privateGet(this, _getNextRequestId).call(this);
          __privateMethod(this, _DbConnectionImpl2_instances, sendMessage_fn).call(this, ClientMessage.Unsubscribe({
            querySetId: { id: querySetId },
            requestId,
            flags: UnsubscribeFlags.SendDroppedRows
          }));
        }
        /**
         * Call a reducer on your SpacetimeDB module.
         *
         * @param reducerName The name of the reducer to call
         * @param argsSerializer The arguments to pass to the reducer
         */
        callReducer(reducerName, argsBuffer, reducerArgs) {
          const encodedReducerName = __privateGet(this, _reducerNameBytes)[reducerName];
          if (encodedReducerName) {
            return __privateMethod(this, _DbConnectionImpl2_instances, callReducerWithEncodedName_fn).call(this, reducerName, encodedReducerName, argsBuffer, reducerArgs);
          }
          return __privateMethod(this, _DbConnectionImpl2_instances, callReducerGeneric_fn).call(this, reducerName, argsBuffer, reducerArgs);
        }
        /**
         * Call a reducer on your SpacetimeDB module with typed arguments.
         * @param reducerSchema The schema of the reducer to call
         * @param callReducerFlags The flags for the reducer call
         * @param params The arguments to pass to the reducer
         */
        callReducerWithParams(reducerName, _paramsType, params) {
          const writer = __privateGet(this, _reducerArgsEncoder);
          writer.clear();
          __privateGet(this, _reducerArgsSerializers)[reducerName].serialize(writer, params);
          const argsBuffer = writer.getBuffer();
          return this.callReducer(reducerName, argsBuffer, params);
        }
        /**
         * Call a reducer on your SpacetimeDB module.
         *
         * @param procedureName The name of the reducer to call
         * @param argsBuffer The arguments to pass to the reducer
         */
        callProcedure(procedureName, argsBuffer) {
          const encodedProcedureName = __privateGet(this, _procedureNameBytes)[procedureName];
          if (encodedProcedureName) {
            return __privateMethod(this, _DbConnectionImpl2_instances, callProcedureWithEncodedName_fn).call(this, procedureName, encodedProcedureName, argsBuffer);
          }
          return __privateMethod(this, _DbConnectionImpl2_instances, callProcedureGeneric_fn).call(this, procedureName, argsBuffer);
        }
        /**
         * Call a reducer on your SpacetimeDB module with typed arguments.
         * @param reducerSchema The schema of the reducer to call
         * @param callReducerFlags The flags for the reducer call
         * @param params The arguments to pass to the reducer
         */
        callProcedureWithParams(procedureName, _paramsType, params, _returnType) {
          const writer = new BinaryWriter(1024);
          const { serializeArgs, deserializeReturn } = __privateGet(this, _procedureSerializers)[procedureName];
          serializeArgs(writer, params);
          const argsBuffer = writer.getBuffer();
          return this.callProcedure(procedureName, argsBuffer).then((returnBuf) => {
            return deserializeReturn(new BinaryReader(returnBuf));
          });
        }
        /**
         * Close the current connection.
         *
         * @example
         *
         * ```ts
         * const connection = DbConnection.builder().build();
         * connection.disconnect()
         * ```
         */
        disconnect() {
          this.isDisconnectRequested = true;
          if (__privateGet(this, _automaticReconnect2)) {
            if (__privateGet(this, _connectionEnded)) {
              __privateGet(this, _emitter3).emit("disconnect", this);
            } else {
              __privateMethod(this, _DbConnectionImpl2_instances, endConnection_fn).call(this, void 0);
            }
          } else {
            this.wsPromise.then((ws) => ws?.close());
          }
        }
        on(eventName, callback) {
          __privateGet(this, _emitter3).on(eventName, callback);
        }
        off(eventName, callback) {
          __privateGet(this, _emitter3).off(eventName, callback);
        }
        onConnect(callback) {
          __privateGet(this, _emitter3).on("connect", callback);
        }
        onAutomaticReconnect(callback) {
          __privateGet(this, _emitter3).on("automaticReconnect", callback);
        }
        onDisconnect(callback) {
          __privateGet(this, _emitter3).on("disconnect", callback);
        }
        onConnectError(callback) {
          __privateGet(this, _emitter3).on("connectError", callback);
        }
        removeOnConnect(callback) {
          __privateGet(this, _emitter3).off("connect", callback);
        }
        removeOnAutomaticReconnect(callback) {
          __privateGet(this, _emitter3).off("automaticReconnect", callback);
        }
        removeOnDisconnect(callback) {
          __privateGet(this, _emitter3).off("disconnect", callback);
        }
        removeOnConnectError(callback) {
          __privateGet(this, _emitter3).off("connectError", callback);
        }
      }, _connectionError = new WeakMap(), _connectionIdHex = new WeakMap(), _sessionIdHex = new WeakMap(), _automaticReconnect2 = new WeakMap(), _reconnectPolicy2 = new WeakMap(), _tokenProvider2 = new WeakMap(), _wsBaseUrl = new WeakMap(), _nameOrAddress2 = new WeakMap(), _createWSFn2 = new WeakMap(), _compression2 = new WeakMap(), _lightMode2 = new WeakMap(), _confirmedReads2 = new WeakMap(), _socketGeneration = new WeakMap(), _hasEverConnected = new WeakMap(), _connectionEnded = new WeakMap(), _reconnectAttempt = new WeakMap(), _reconnectTimer = new WeakMap(), _forceTokenRefresh = new WeakMap(), _usedFreshToken = new WeakMap(), _livenessCleanup = new WeakMap(), _pendingReplay = new WeakMap(), _preparingReplay = new WeakMap(), _socketEstablished = new WeakMap(), _queryId = new WeakMap(), _requestId = new WeakMap(), _eventId = new WeakMap(), _emitter3 = new WeakMap(), _inboundQueue = new WeakMap(), _inboundQueueOffset = new WeakMap(), _isDrainingInboundQueue = new WeakMap(), _outboundQueue = new WeakMap(), _isOutboundFlushScheduled = new WeakMap(), _negotiatedWsProtocol = new WeakMap(), _subscriptionManager = new WeakMap(), _remoteModule = new WeakMap(), _reducerCallbacks = new WeakMap(), _reducerCallInfo = new WeakMap(), _procedureCallbacks = new WeakMap(), _pendingCallRejecters = new WeakMap(), _rowDeserializers = new WeakMap(), _rowIdMetadata = new WeakMap(), _reducerArgsSerializers = new WeakMap(), _procedureSerializers = new WeakMap(), _reducerNameBytes = new WeakMap(), _procedureNameBytes = new WeakMap(), _sourceNameToTableDef = new WeakMap(), _messageReader = new WeakMap(), _rowListReader = new WeakMap(), _clientFrameEncoder = new WeakMap(), _boundSubscriptionBuilder = new WeakMap(), _boundDisconnect = new WeakMap(), _DbConnectionImpl2_instances = new WeakSet(), openSocket_fn = async function() {
        const generation = ++__privateWrapper(this, _socketGeneration)._;
        if (__privateGet(this, _hasEverConnected)) {
          __privateMethod(this, _DbConnectionImpl2_instances, setConnectionId_fn).call(this, ConnectionId.random());
        }
        __privateSet(this, _usedFreshToken, false);
        const url = new URL(__privateGet(this, _wsBaseUrl).toString());
        url.searchParams.set("connection_id", __privateGet(this, _connectionIdHex));
        try {
          const authToken = await __privateMethod(this, _DbConnectionImpl2_instances, tokenForAttempt_fn).call(this);
          if (generation !== __privateGet(this, _socketGeneration) || __privateGet(this, _connectionEnded)) {
            return void 0;
          }
          this.token = authToken;
          const ws = await __privateGet(this, _createWSFn2).call(this, {
            url,
            nameOrAddress: __privateGet(this, _nameOrAddress2),
            wsProtocol: [...PREFERRED_WS_PROTOCOLS],
            authToken,
            compression: __privateGet(this, _compression2),
            lightMode: __privateGet(this, _lightMode2),
            confirmedReads: __privateGet(this, _confirmedReads2),
            connectionId: __privateGet(this, _connectionIdHex),
            sessionId: __privateGet(this, _automaticReconnect2) ? __privateGet(this, _sessionIdHex) : void 0
          });
          if (generation !== __privateGet(this, _socketGeneration) || __privateGet(this, _connectionEnded)) {
            ws.close();
            return void 0;
          }
          this.ws = ws;
          __privateSet(this, _socketEstablished, false);
          const isCurrent = () => generation === __privateGet(this, _socketGeneration) && !__privateGet(this, _connectionEnded);
          const handleLoss = (error, isErrorEvent) => {
            if (!isCurrent()) return;
            this.isActive = false;
            if (!__privateGet(this, _automaticReconnect2)) {
              __privateGet(this, _emitter3).emit(
                isErrorEvent ? "connectError" : "disconnect",
                this,
                isErrorEvent ? error : __privateGet(this, _connectionError)
              );
            } else if (__privateGet(this, _socketEstablished)) {
              __privateMethod(this, _DbConnectionImpl2_instances, handleConnectionLoss_fn).call(this, error);
            } else {
              __privateMethod(this, _DbConnectionImpl2_instances, handleAttemptFailure_fn).call(this, error);
            }
          };
          ws.onclose = (event) => {
            if (!isCurrent()) return;
            if (__privateGet(this, _automaticReconnect2) && __privateGet(this, _hasEverConnected) && !__privateGet(this, _socketEstablished) && event.code === SESSION_BUSY_CLOSE_CODE) {
              __privateMethod(this, _DbConnectionImpl2_instances, discardSocket_fn).call(this);
              const delayMs = __privateMethod(this, _DbConnectionImpl2_instances, reconnectDelayMs_fn).call(this, 1);
              __privateGet(this, _emitter3).emit(
                "connectError",
                this,
                new Error("Session busy"),
                __privateGet(this, _reconnectAttempt),
                delayMs
              );
              __privateMethod(this, _DbConnectionImpl2_instances, scheduleReconnect_fn).call(this, __privateGet(this, _reconnectAttempt), delayMs);
              return;
            }
            const message = `WebSocket closed (code ${event.code}${event.reason ? `: ${event.reason}` : ""})`;
            const error = [1002, 1003, 1007, 1008].includes(event.code) ? new WebSocketProtocolError(message) : new Error(message);
            handleLoss(error, false);
          };
          ws.onerror = (event) => {
            if (!isCurrent()) return;
            const error = errorFromEvent(event, "WebSocket error");
            if (!__privateGet(this, _automaticReconnect2) && __privateGet(this, _hasEverConnected)) {
              this.isActive = false;
              __privateSet(this, _connectionError, error);
              ws.close();
              return;
            }
            handleLoss(error, true);
          };
          ws.onopen = () => {
            if (isCurrent()) __privateMethod(this, _DbConnectionImpl2_instances, handleOnOpen_fn).call(this);
          };
          ws.onmessage = (message) => {
            if (isCurrent()) __privateMethod(this, _DbConnectionImpl2_instances, handleOnMessage_fn).call(this, message);
          };
          return ws;
        } catch (e) {
          if (generation !== __privateGet(this, _socketGeneration) || __privateGet(this, _connectionEnded)) {
            return void 0;
          }
          stdbLogger("error", "Error connecting to SpacetimeDB WS");
          this.isActive = false;
          __privateMethod(this, _DbConnectionImpl2_instances, handleAttemptFailure_fn).call(this, errorFromEvent(e, "Failed to connect"));
          return void 0;
        }
      }, tokenForAttempt_fn = async function() {
        if (!__privateGet(this, _tokenProvider2) || !__privateGet(this, _hasEverConnected)) {
          return this.token;
        }
        if (!__privateGet(this, _forceTokenRefresh) && !tokenNeedsRefresh(this.token)) {
          return this.token;
        }
        const token = await __privateGet(this, _tokenProvider2).call(this);
        __privateSet(this, _forceTokenRefresh, false);
        __privateSet(this, _usedFreshToken, true);
        return token;
      }, handleConnectionLoss_fn = function(error) {
        if (__privateGet(this, _connectionEnded)) {
          return;
        }
        __privateMethod(this, _DbConnectionImpl2_instances, discardSocket_fn).call(this);
        __privateMethod(this, _DbConnectionImpl2_instances, failInFlightCalls_fn).call(this, new UnknownCallResultError());
        const willReconnect = __privateGet(this, _automaticReconnect2) && !this.isDisconnectRequested && !(error instanceof WebSocketProtocolError);
        if (!willReconnect) {
          __privateMethod(this, _DbConnectionImpl2_instances, endConnection_fn).call(this, error);
          return;
        }
        const attempt = __privateGet(this, _reconnectAttempt) + 1;
        const delayMs = __privateMethod(this, _DbConnectionImpl2_instances, reconnectDelayMs_fn).call(this, attempt);
        try {
          __privateGet(this, _emitter3).emit("disconnect", this, error, attempt, delayMs);
        } finally {
          __privateMethod(this, _DbConnectionImpl2_instances, scheduleReconnect_fn).call(this, attempt, delayMs);
        }
      }, handleAttemptFailure_fn = function(error) {
        if (__privateGet(this, _connectionEnded)) {
          return;
        }
        __privateMethod(this, _DbConnectionImpl2_instances, discardSocket_fn).call(this);
        __privateMethod(this, _DbConnectionImpl2_instances, failInFlightCalls_fn).call(this, new UnknownCallResultError());
        const willReconnect = __privateGet(this, _automaticReconnect2) && __privateGet(this, _hasEverConnected) && !this.isDisconnectRequested && !isTerminalConnectError(error) && !(isAuthError(error) && (!__privateGet(this, _tokenProvider2) || __privateGet(this, _usedFreshToken)));
        if (!willReconnect) {
          __privateMethod(this, _DbConnectionImpl2_instances, endConnection_fn).call(this, void 0, { alreadyReported: true });
          __privateGet(this, _emitter3).emit("connectError", this, error);
          return;
        }
        if (__privateGet(this, _tokenProvider2) && isAuthError(error)) {
          __privateSet(this, _forceTokenRefresh, true);
        }
        const attempt = __privateGet(this, _reconnectAttempt) + 1;
        const delayMs = __privateMethod(this, _DbConnectionImpl2_instances, reconnectDelayMs_fn).call(this, attempt);
        try {
          __privateGet(this, _emitter3).emit("connectError", this, error, attempt, delayMs);
        } finally {
          __privateMethod(this, _DbConnectionImpl2_instances, scheduleReconnect_fn).call(this, attempt, delayMs);
        }
      }, reconnectDelayMs_fn = function(attempt) {
        return computeReconnectDelayMs(attempt, Math.random, __privateGet(this, _reconnectPolicy2));
      }, scheduleReconnect_fn = function(attempt, delayMs) {
        if (__privateGet(this, _connectionEnded) || this.isDisconnectRequested) return;
        __privateSet(this, _reconnectAttempt, attempt);
        __privateMethod(this, _DbConnectionImpl2_instances, clearReconnectTimer_fn).call(this);
        __privateSet(this, _reconnectTimer, setTimeout(() => {
          __privateSet(this, _reconnectTimer, void 0);
          if (__privateGet(this, _connectionEnded) || this.isDisconnectRequested) {
            return;
          }
          this.wsPromise = __privateMethod(this, _DbConnectionImpl2_instances, openSocket_fn).call(this);
        }, delayMs));
      }, clearReconnectTimer_fn = function() {
        if (__privateGet(this, _reconnectTimer) !== void 0) {
          clearTimeout(__privateGet(this, _reconnectTimer));
          __privateSet(this, _reconnectTimer, void 0);
        }
      }, endConnection_fn = function(disconnectError, options) {
        if (__privateGet(this, _connectionEnded)) {
          return;
        }
        __privateSet(this, _connectionEnded, true);
        this.isActive = false;
        __privateMethod(this, _DbConnectionImpl2_instances, clearReconnectTimer_fn).call(this);
        __privateMethod(this, _DbConnectionImpl2_instances, discardSocket_fn).call(this);
        __privateMethod(this, _DbConnectionImpl2_instances, removeLivenessListeners_fn).call(this);
        __privateMethod(this, _DbConnectionImpl2_instances, failInFlightCalls_fn).call(this, new UnknownCallResultError());
        if (!options?.alreadyReported) {
          __privateGet(this, _emitter3).emit("disconnect", this, disconnectError);
        }
      }, failInFlightCalls_fn = function(error) {
        const rejecters = [...__privateGet(this, _pendingCallRejecters).values()];
        __privateGet(this, _pendingCallRejecters).clear();
        __privateGet(this, _reducerCallbacks).clear();
        __privateGet(this, _reducerCallInfo).clear();
        __privateGet(this, _procedureCallbacks).clear();
        for (const reject of rejecters) {
          reject(error);
        }
      }, discardSocket_fn = function() {
        __privateSet(this, _socketGeneration, __privateGet(this, _socketGeneration) + 1);
        this.isActive = false;
        __privateSet(this, _socketEstablished, false);
        __privateSet(this, _pendingReplay, void 0);
        __privateSet(this, _preparingReplay, __privateGet(this, _hasEverConnected));
        __privateGet(this, _outboundQueue).length = 0;
        __privateGet(this, _inboundQueue).length = 0;
        const ws = this.ws;
        this.ws = void 0;
        ws?.close();
        for (const [id, entry] of __privateGet(this, _subscriptionManager).subscriptions) {
          if (entry.unsubscribeRequested) __privateMethod(this, _DbConnectionImpl2_instances, endSubscription_fn).call(this, id);
        }
      }, // Resume events recover sockets that closed silently while the page was frozen.
      installLivenessListeners_fn = function() {
        if (!__privateGet(this, _automaticReconnect2) || __privateGet(this, _livenessCleanup)) {
          return;
        }
        const hasEvents = (target) => typeof target?.addEventListener === "function" && typeof target.removeEventListener === "function";
        const doc = typeof document !== "undefined" && hasEvents(document) ? document : void 0;
        const win = typeof window !== "undefined" && hasEvents(window) ? window : void 0;
        if (!doc && !win) {
          return;
        }
        const onResume = () => __privateMethod(this, _DbConnectionImpl2_instances, handleLivenessResume_fn).call(this);
        const onVisibilityChange = () => {
          if (doc?.visibilityState === "visible") {
            onResume();
          }
        };
        doc?.addEventListener("visibilitychange", onVisibilityChange);
        win?.addEventListener("focus", onResume);
        win?.addEventListener("online", onResume);
        win?.addEventListener("pageshow", onResume);
        __privateSet(this, _livenessCleanup, () => {
          doc?.removeEventListener("visibilitychange", onVisibilityChange);
          win?.removeEventListener("focus", onResume);
          win?.removeEventListener("online", onResume);
          win?.removeEventListener("pageshow", onResume);
          __privateSet(this, _livenessCleanup, void 0);
        });
      }, removeLivenessListeners_fn = function() {
        var _a16;
        (_a16 = __privateGet(this, _livenessCleanup)) == null ? void 0 : _a16.call(this);
      }, handleLivenessResume_fn = function() {
        if (__privateGet(this, _connectionEnded) || this.isDisconnectRequested) {
          return;
        }
        if (this.isSocketClosed) {
          const error = new Error("WebSocket closed while suspended");
          if (__privateGet(this, _socketEstablished)) __privateMethod(this, _DbConnectionImpl2_instances, handleConnectionLoss_fn).call(this, error);
          else __privateMethod(this, _DbConnectionImpl2_instances, handleAttemptFailure_fn).call(this, error);
          return;
        }
        if (__privateGet(this, _reconnectTimer) !== void 0) {
          __privateMethod(this, _DbConnectionImpl2_instances, clearReconnectTimer_fn).call(this);
          this.wsPromise = __privateMethod(this, _DbConnectionImpl2_instances, openSocket_fn).call(this);
        }
      }, _getNextQueryId = new WeakMap(), _getNextRequestId = new WeakMap(), makeDbView_fn = function() {
        const view = /* @__PURE__ */ Object.create(null);
        for (const tbl of Object.values(__privateGet(this, _sourceNameToTableDef))) {
          const [target, key] = accessorSlot(view, tbl.accessorName);
          Object.defineProperty(target, key, {
            enumerable: true,
            configurable: false,
            get: () => this.clientCache.getOrCreateTable(tbl)
          });
        }
        return view;
      }, makeReducers_fn = function(def) {
        const out = {};
        for (const reducer of def.reducers) {
          const reducerName = reducer.name;
          const encodedReducerName = __privateGet(this, _reducerNameBytes)[reducerName];
          const [target, key] = accessorSlot(out, reducer.accessorName);
          const { serialize: serializeArgs } = __privateGet(this, _reducerArgsSerializers)[reducerName];
          target[key] = (params) => {
            const writer = __privateGet(this, _reducerArgsEncoder);
            writer.clear();
            serializeArgs(writer, params);
            const argsBuffer = writer.getBuffer();
            return __privateMethod(this, _DbConnectionImpl2_instances, callReducerWithEncodedName_fn).call(this, reducerName, encodedReducerName, argsBuffer, params);
          };
        }
        return out;
      }, makeProcedures_fn = function(def) {
        const out = {};
        const writer = new BinaryWriter(1024);
        for (const procedure of def.procedures) {
          const procedureName = procedure.name;
          const encodedProcedureName = __privateGet(this, _procedureNameBytes)[procedureName];
          const [target, key] = accessorSlot(out, procedure.accessorName);
          const { serializeArgs, deserializeReturn } = __privateGet(this, _procedureSerializers)[procedureName];
          target[key] = (params) => {
            writer.clear();
            serializeArgs(writer, params);
            const argsBuffer = writer.getBuffer();
            return __privateMethod(this, _DbConnectionImpl2_instances, callProcedureWithEncodedName_fn).call(this, procedureName, encodedProcedureName, argsBuffer).then((returnBuf) => {
              return deserializeReturn(new BinaryReader(returnBuf));
            });
          };
        }
        return out;
      }, makeEventContext_fn = function(event) {
        return {
          db: this.db,
          reducers: this.reducers,
          isActive: this.isActive,
          subscriptionBuilder: __privateGet(this, _boundSubscriptionBuilder),
          disconnect: __privateGet(this, _boundDisconnect),
          event
        };
      }, sendSubscription_fn = function(querySetId, querySql) {
        const requestId = __privateGet(this, _getNextRequestId).call(this);
        __privateMethod(this, _DbConnectionImpl2_instances, sendMessage_fn).call(this, ClientMessage.Subscribe({
          queryStrings: querySql,
          querySetId: { id: querySetId },
          requestId
        }));
      }, replaySubscriptions_fn = function() {
        const entries = [...__privateGet(this, _subscriptionManager).subscriptions.entries()];
        const sets = [];
        const replayed = /* @__PURE__ */ new Map();
        for (const [, entry] of entries) {
          const querySetId = __privateGet(this, _getNextQueryId).call(this);
          entry.handle.rebindQuerySetId(querySetId);
          replayed.set(querySetId, entry);
          sets.push({
            querySetId: { id: querySetId },
            queryStrings: entry.querySql
          });
        }
        __privateGet(this, _subscriptionManager).subscriptions = replayed;
        const requestId = __privateGet(this, _getNextRequestId).call(this);
        __privateSet(this, _pendingReplay, {
          requestId,
          querySetIds: new Set(replayed.keys())
        });
        __privateSet(this, _preparingReplay, false);
        if (sets.length === 0) {
          __privateMethod(this, _DbConnectionImpl2_instances, applyReplayBatch_fn).call(this, { requestId, results: [] });
          return;
        }
        __privateMethod(this, _DbConnectionImpl2_instances, sendMessage_fn).call(this, ClientMessage.SubscribeBatch({
          requestId,
          sets
        }));
      }, applyReplayBatch_fn = function(applied) {
        const pending = __privateGet(this, _pendingReplay);
        const resultIds = new Set(
          applied.results.map((result) => result.querySetId.id)
        );
        if (!pending || pending.requestId !== applied.requestId || resultIds.size !== applied.results.length || resultIds.size !== pending.querySetIds.size || [...resultIds].some((id) => !pending.querySetIds.has(id))) {
          __privateMethod(this, _DbConnectionImpl2_instances, handleProtocolError_fn).call(this, new Error("Unexpected subscription replay response"));
          return;
        }
        __privateSet(this, _pendingReplay, void 0);
        const event = {
          id: __privateMethod(this, _DbConnectionImpl2_instances, nextEventId_fn).call(this),
          tag: "SubscribeApplied"
        };
        const eventContext = __privateMethod(this, _DbConnectionImpl2_instances, makeEventContext_fn).call(this, event);
        const tableUpdates = [];
        for (const tableDef of Object.values(__privateGet(this, _sourceNameToTableDef))) {
          const table2 = this.clientCache.tables.get(tableDef.accessorName);
          const operations = table2?.snapshotDeleteOperations() ?? [];
          if (operations.length > 0) {
            tableUpdates.push({ tableName: tableDef.sourceName, operations });
          }
        }
        const failures = [];
        for (const result of applied.results) {
          const entry = __privateGet(this, _subscriptionManager).subscriptions.get(
            result.querySetId.id
          );
          if (!entry) {
            continue;
          }
          if (result.outcome.tag === "Error") {
            __privateGet(this, _subscriptionManager).subscriptions.delete(result.querySetId.id);
            failures.push({ entry, error: result.outcome.value });
            continue;
          }
          tableUpdates.push(
            ...__privateMethod(this, _DbConnectionImpl2_instances, queryRowsToTableUpdates_fn).call(this, result.outcome.value, "insert")
          );
        }
        const merged = __privateMethod(this, _DbConnectionImpl2_instances, mergeTableUpdates_fn).call(this, tableUpdates);
        const callbacks = __privateMethod(this, _DbConnectionImpl2_instances, applyTableUpdates_fn).call(this, merged, eventContext, {
          // A row which is unchanged across the outage appears as a
          // delete/insert pair and must produce no callback.
          skipIdenticalUpdates: true
        });
        const { event: _, ...subscriptionEventContext } = eventContext;
        for (const [querySetId, entry] of __privateGet(this, _subscriptionManager).subscriptions) {
          if (pending.querySetIds.has(querySetId)) {
            entry.emitter.emit("applied", subscriptionEventContext);
          }
        }
        for (const { entry, error: message } of failures) {
          const error = Error(message);
          const errorEventContext = __privateMethod(this, _DbConnectionImpl2_instances, makeEventContext_fn).call(this, {
            id: __privateMethod(this, _DbConnectionImpl2_instances, nextEventId_fn).call(this),
            tag: "Error",
            value: error
          });
          entry.emitter.emit(
            "error",
            { ...errorEventContext, event: error },
            error
          );
        }
        __privateMethod(this, _DbConnectionImpl2_instances, dispatchPendingCallbacks_fn).call(this, callbacks);
      }, endSubscription_fn = function(querySetId) {
        const entry = __privateGet(this, _subscriptionManager).subscriptions.get(querySetId);
        __privateGet(this, _subscriptionManager).subscriptions.delete(querySetId);
        const { event: _, ...ctx } = __privateMethod(this, _DbConnectionImpl2_instances, makeEventContext_fn).call(this, {
          id: __privateMethod(this, _DbConnectionImpl2_instances, nextEventId_fn).call(this),
          tag: "UnsubscribeApplied"
        });
        entry?.emitter.emit("end", ctx);
      }, parseRowList_fn = function(type, tableName, rowList) {
        const buffer = rowList.rowsData;
        const reader = __privateGet(this, _rowListReader);
        const rows = [];
        const deserializeRow = __privateGet(this, _rowDeserializers)[tableName];
        const { primaryKeyColName, primaryKeyColType } = __privateGet(this, _rowIdMetadata)[tableName];
        const sizeHint = rowList.sizeHint;
        if (sizeHint.tag === "FixedSize" && sizeHint.value === 0) {
          throw new Error("Fixed-size BSATN row list cannot have zero-sized rows");
        }
        const rowCount = sizeHint.tag === "RowOffsets" ? sizeHint.value.length : Math.floor(buffer.length / sizeHint.value);
        const rowStart = (i) => sizeHint.tag === "RowOffsets" ? Number(sizeHint.value[i]) : i * sizeHint.value;
        for (let i = 0; i < rowCount; i++) {
          const end = i + 1 < rowCount ? rowStart(i + 1) : buffer.length;
          const rowBytes = buffer.subarray(rowStart(i), end);
          reader.reset(rowBytes);
          const row = deserializeRow(reader);
          let rowId = void 0;
          if (primaryKeyColName !== void 0 && primaryKeyColType !== void 0) {
            rowId = AlgebraicType.intoMapKey(
              primaryKeyColType,
              row[primaryKeyColName]
            );
          } else {
            rowId = (0, import_base64_js.fromByteArray)(rowBytes);
          }
          rows.push({ type, rowId, row });
        }
        return rows;
      }, // Take a bunch of table updates and ensure that there is at most one update per table.
      mergeTableUpdates_fn = function(updates) {
        const merged = /* @__PURE__ */ new Map();
        for (const update of updates) {
          const ops = merged.get(update.tableName);
          if (ops) {
            for (const op of update.operations) ops.push(op);
          } else {
            merged.set(update.tableName, update.operations.slice());
          }
        }
        return Array.from(merged, ([tableName, operations]) => ({
          tableName,
          operations
        }));
      }, queryRowsToTableUpdates_fn = function(rows, opType) {
        const updates = [];
        for (const tableRows of rows.tables) {
          updates.push({
            tableName: tableRows.table,
            operations: __privateMethod(this, _DbConnectionImpl2_instances, parseRowList_fn).call(this, opType, tableRows.table, tableRows.rows)
          });
        }
        return __privateMethod(this, _DbConnectionImpl2_instances, mergeTableUpdates_fn).call(this, updates);
      }, tableUpdateRowsToOperations_fn = function(tableName, rows) {
        if (rows.tag === "PersistentTable") {
          const inserts = __privateMethod(this, _DbConnectionImpl2_instances, parseRowList_fn).call(this, "insert", tableName, rows.value.inserts);
          const deletes = __privateMethod(this, _DbConnectionImpl2_instances, parseRowList_fn).call(this, "delete", tableName, rows.value.deletes);
          return inserts.concat(deletes);
        }
        if (rows.tag === "EventTable") {
          return __privateMethod(this, _DbConnectionImpl2_instances, parseRowList_fn).call(this, "insert", tableName, rows.value.events);
        }
        return [];
      }, querySetUpdateToTableUpdates_fn = function(querySetUpdate) {
        const updates = [];
        for (const tableUpdate of querySetUpdate.tables) {
          let operations = [];
          for (const rows of tableUpdate.rows) {
            operations = operations.concat(
              __privateMethod(this, _DbConnectionImpl2_instances, tableUpdateRowsToOperations_fn).call(this, tableUpdate.tableName, rows)
            );
          }
          updates.push({
            tableName: tableUpdate.tableName,
            operations
          });
        }
        return __privateMethod(this, _DbConnectionImpl2_instances, mergeTableUpdates_fn).call(this, updates);
      }, flushOutboundQueue_fn = function(wsResolved) {
        if (__privateGet(this, _negotiatedWsProtocol) === V3_WS_PROTOCOL) {
          __privateMethod(this, _DbConnectionImpl2_instances, flushOutboundQueueV3_fn).call(this, wsResolved);
          return;
        }
        __privateMethod(this, _DbConnectionImpl2_instances, flushOutboundQueueV2_fn).call(this, wsResolved);
      }, flushOutboundQueueV2_fn = function(wsResolved) {
        const pending = __privateGet(this, _outboundQueue).splice(0);
        for (const message of pending) {
          wsResolved.send(message);
        }
      }, flushOutboundQueueV3_fn = function(wsResolved) {
        if (__privateGet(this, _outboundQueue).length === 0) {
          return;
        }
        const batchSize = countClientMessagesForV3Frame(
          __privateGet(this, _outboundQueue),
          MAX_V3_OUTBOUND_FRAME_BYTES
        );
        wsResolved.send(
          encodeClientMessagesV3(
            __privateGet(this, _clientFrameEncoder),
            __privateGet(this, _outboundQueue),
            batchSize
          )
        );
        if (batchSize === __privateGet(this, _outboundQueue).length) {
          __privateGet(this, _outboundQueue).length = 0;
          return;
        }
        __privateGet(this, _outboundQueue).copyWithin(0, batchSize);
        __privateGet(this, _outboundQueue).length -= batchSize;
        if (__privateGet(this, _outboundQueue).length > 0) {
          __privateMethod(this, _DbConnectionImpl2_instances, scheduleDeferredOutboundFlush_fn).call(this);
        }
      }, scheduleOutboundFlush_fn = function() {
        __privateMethod(this, _DbConnectionImpl2_instances, scheduleOutboundFlushWith_fn).call(this, "microtask");
      }, scheduleDeferredOutboundFlush_fn = function() {
        __privateMethod(this, _DbConnectionImpl2_instances, scheduleOutboundFlushWith_fn).call(this, "next-task");
      }, scheduleOutboundFlushWith_fn = function(schedule) {
        if (__privateGet(this, _isOutboundFlushScheduled)) {
          return;
        }
        __privateSet(this, _isOutboundFlushScheduled, true);
        const flush = () => {
          __privateSet(this, _isOutboundFlushScheduled, false);
          if (this.ws && this.isActive) {
            __privateMethod(this, _DbConnectionImpl2_instances, flushOutboundQueue_fn).call(this, this.ws);
          }
        };
        if (schedule === "next-task") {
          setTimeout(flush, 0);
        } else {
          queueMicrotask(flush);
        }
      }, _reducerArgsEncoder = new WeakMap(), _clientMessageEncoder = new WeakMap(), sendEncodedMessage_fn = function(encoded, describe) {
        stdbLogger("trace", describe);
        if (this.ws && this.isActive) {
          if (__privateGet(this, _negotiatedWsProtocol) === V2_WS_PROTOCOL) {
            if (__privateGet(this, _outboundQueue).length) __privateMethod(this, _DbConnectionImpl2_instances, flushOutboundQueue_fn).call(this, this.ws);
            this.ws.send(encoded);
            return;
          }
          __privateGet(this, _outboundQueue).push(encoded.slice());
          __privateMethod(this, _DbConnectionImpl2_instances, scheduleOutboundFlush_fn).call(this);
        } else {
          __privateGet(this, _outboundQueue).push(encoded.slice());
        }
      }, rejectCallIfDisconnected_fn = function() {
        return __privateGet(this, _automaticReconnect2) && !this.isActive ? new DisconnectedError() : void 0;
      }, sendMessage_fn = function(message) {
        const writer = __privateGet(this, _clientMessageEncoder);
        writer.clear();
        ClientMessage.serialize(writer, message);
        const encoded = writer.getBuffer();
        const isLive = !!(this.ws && this.isActive);
        __privateMethod(this, _DbConnectionImpl2_instances, sendEncodedMessage_fn).call(this, encoded, () => isLive ? `Sending message to server: ${stringify2(message)}` : `Queuing message to server: ${stringify2(message)}`);
      }, sendCallReducerMessage_fn = function(requestId, reducerNameBytes, argsBuffer) {
        const writer = __privateGet(this, _clientMessageEncoder);
        writer.clear();
        writer.writeByte(CLIENT_MESSAGE_CALL_REDUCER_TAG);
        writer.writeU32(requestId);
        writer.writeU8(0);
        writer.writeUInt8Array(reducerNameBytes);
        writer.writeUInt8Array(argsBuffer);
        const encoded = writer.getBuffer();
        __privateMethod(this, _DbConnectionImpl2_instances, sendEncodedMessage_fn).call(this, encoded, () => `Sending reducer call message to server: requestId=${requestId}`);
      }, sendCallProcedureMessage_fn = function(requestId, procedureNameBytes, argsBuffer) {
        const writer = __privateGet(this, _clientMessageEncoder);
        writer.clear();
        writer.writeByte(CLIENT_MESSAGE_CALL_PROCEDURE_TAG);
        writer.writeU32(requestId);
        writer.writeU8(0);
        writer.writeUInt8Array(procedureNameBytes);
        writer.writeUInt8Array(argsBuffer);
        const encoded = writer.getBuffer();
        __privateMethod(this, _DbConnectionImpl2_instances, sendEncodedMessage_fn).call(this, encoded, () => `Sending procedure call message to server: requestId=${requestId}`);
      }, setConnectionId_fn = function(connectionId) {
        this.connectionId = connectionId;
        __privateSet(this, _connectionIdHex, connectionId.toHexString());
      }, nextEventId_fn = function() {
        __privateSet(this, _eventId, __privateGet(this, _eventId) + 1);
        return `${__privateGet(this, _connectionIdHex)}:${__privateGet(this, _eventId)}`;
      }, /**
       * Handles WebSocket onOpen event.
       */
      handleOnOpen_fn = function() {
        if (this.ws) {
          __privateSet(this, _negotiatedWsProtocol, normalizeWsProtocol(this.ws.protocol));
        }
        this.isActive = !__privateGet(this, _automaticReconnect2);
        __privateMethod(this, _DbConnectionImpl2_instances, installLivenessListeners_fn).call(this);
        if (this.ws && this.isActive) {
          __privateMethod(this, _DbConnectionImpl2_instances, flushOutboundQueue_fn).call(this, this.ws);
        }
      }, applyTableUpdates_fn = function(tableUpdates, eventContext, options) {
        const pendingCallbacks = [];
        for (const tableUpdate of tableUpdates) {
          const tableName = tableUpdate.tableName;
          const tableDef = __privateGet(this, _sourceNameToTableDef)[tableName];
          const table2 = this.clientCache.getOrCreateTable(tableDef);
          const newCallbacks = table2.applyOperations(
            tableUpdate.operations,
            eventContext,
            options
          );
          for (const callback of newCallbacks) {
            pendingCallbacks.push(callback);
          }
        }
        return pendingCallbacks;
      }, applyTransactionUpdates_fn = function(eventContext, tu) {
        const allUpdates = [];
        for (const querySetUpdate of tu.querySets) {
          const tableUpdates = __privateMethod(this, _DbConnectionImpl2_instances, querySetUpdateToTableUpdates_fn).call(this, querySetUpdate);
          for (const update of tableUpdates) {
            allUpdates.push(update);
          }
        }
        return __privateMethod(this, _DbConnectionImpl2_instances, applyTableUpdates_fn).call(this, __privateMethod(this, _DbConnectionImpl2_instances, mergeTableUpdates_fn).call(this, allUpdates), eventContext);
      }, dispatchPendingCallbacks_fn = function(callbacks) {
        stdbLogger(
          "trace",
          () => `Calling ${callbacks.length} triggered row callbacks`
        );
        for (const callback of callbacks) {
          callback.cb();
        }
      }, processServerMessage_fn = function(serverMessage) {
        stdbLogger(
          "trace",
          () => `Processing server message: ${stringify2(serverMessage)}`
        );
        if (__privateGet(this, _automaticReconnect2) && serverMessage.tag === "InitialConnection" === __privateGet(this, _socketEstablished)) {
          __privateMethod(this, _DbConnectionImpl2_instances, handleProtocolError_fn).call(this, new Error("Unexpected message during connection handshake"));
          return;
        }
        switch (serverMessage.tag) {
          case "InitialConnection": {
            const isReconnect = __privateGet(this, _hasEverConnected);
            if (isReconnect && this.identity && !this.identity.isEqual(serverMessage.value.identity)) {
              const error = new IdentityChangedError();
              __privateMethod(this, _DbConnectionImpl2_instances, endConnection_fn).call(this, void 0, { alreadyReported: true });
              __privateGet(this, _emitter3).emit("connectError", this, error);
              break;
            }
            this.identity = serverMessage.value.identity;
            if (!this.token && serverMessage.value.token) {
              this.token = serverMessage.value.token;
            }
            __privateMethod(this, _DbConnectionImpl2_instances, setConnectionId_fn).call(this, serverMessage.value.connectionId);
            this.isActive = true;
            __privateSet(this, _hasEverConnected, true);
            __privateSet(this, _socketEstablished, true);
            __privateSet(this, _reconnectAttempt, 0);
            __privateGet(this, _emitter3).emit(
              isReconnect ? "automaticReconnect" : "connect",
              this,
              this.identity,
              this.token
            );
            if (__privateGet(this, _connectionEnded)) break;
            if (isReconnect) {
              __privateMethod(this, _DbConnectionImpl2_instances, replaySubscriptions_fn).call(this);
            } else if (__privateGet(this, _preparingReplay)) {
              __privateSet(this, _preparingReplay, false);
              for (const [id, entry] of __privateGet(this, _subscriptionManager).subscriptions) {
                __privateMethod(this, _DbConnectionImpl2_instances, sendSubscription_fn).call(this, id, entry.querySql);
              }
            }
            if (this.ws) __privateMethod(this, _DbConnectionImpl2_instances, flushOutboundQueue_fn).call(this, this.ws);
            break;
          }
          case "SubscribeApplied": {
            const querySetId = serverMessage.value.querySetId.id;
            const subscription = __privateGet(this, _subscriptionManager).subscriptions.get(querySetId);
            if (!subscription) {
              stdbLogger(
                "error",
                `Received SubscribeApplied for unknown querySetId ${querySetId}.`
              );
              return;
            }
            const event = {
              id: __privateMethod(this, _DbConnectionImpl2_instances, nextEventId_fn).call(this),
              tag: "SubscribeApplied"
            };
            const eventContext = __privateMethod(this, _DbConnectionImpl2_instances, makeEventContext_fn).call(this, event);
            const tableUpdates = __privateMethod(this, _DbConnectionImpl2_instances, queryRowsToTableUpdates_fn).call(this, serverMessage.value.rows, "insert");
            const callbacks = __privateMethod(this, _DbConnectionImpl2_instances, applyTableUpdates_fn).call(this, tableUpdates, eventContext);
            const { event: _, ...subscriptionEventContext } = eventContext;
            subscription.emitter.emit("applied", subscriptionEventContext);
            __privateMethod(this, _DbConnectionImpl2_instances, dispatchPendingCallbacks_fn).call(this, callbacks);
            break;
          }
          case "UnsubscribeApplied": {
            const querySetId = serverMessage.value.querySetId.id;
            const subscription = __privateGet(this, _subscriptionManager).subscriptions.get(querySetId);
            if (!subscription) {
              stdbLogger(
                "error",
                `Received UnsubscribeApplied for unknown querySetId ${querySetId}.`
              );
              return;
            }
            const event = {
              id: __privateMethod(this, _DbConnectionImpl2_instances, nextEventId_fn).call(this),
              tag: "UnsubscribeApplied"
            };
            const eventContext = __privateMethod(this, _DbConnectionImpl2_instances, makeEventContext_fn).call(this, event);
            const tableUpdates = serverMessage.value.rows ? __privateMethod(this, _DbConnectionImpl2_instances, queryRowsToTableUpdates_fn).call(this, serverMessage.value.rows, "delete") : [];
            const callbacks = __privateMethod(this, _DbConnectionImpl2_instances, applyTableUpdates_fn).call(this, tableUpdates, eventContext);
            const { event: _, ...subscriptionEventContext } = eventContext;
            subscription.emitter.emit("end", subscriptionEventContext);
            __privateGet(this, _subscriptionManager).subscriptions.delete(querySetId);
            __privateMethod(this, _DbConnectionImpl2_instances, dispatchPendingCallbacks_fn).call(this, callbacks);
            break;
          }
          case "SubscriptionError": {
            const querySetId = serverMessage.value.querySetId.id;
            const requestId = serverMessage.value.requestId;
            const error = Error(serverMessage.value.error);
            const event = {
              id: __privateMethod(this, _DbConnectionImpl2_instances, nextEventId_fn).call(this),
              tag: "Error",
              value: error
            };
            const eventContext = __privateMethod(this, _DbConnectionImpl2_instances, makeEventContext_fn).call(this, event);
            const errorContext = {
              ...eventContext,
              event: error
            };
            if (requestId == null) {
              stdbLogger(
                "error",
                `Disconnecting due to error for a previously applied subscription: ${serverMessage.value.error}`
              );
              this.disconnect();
              break;
            }
            const subscription = __privateGet(this, _subscriptionManager).subscriptions.get(querySetId);
            if (subscription) {
              subscription.emitter.emit("error", errorContext, error);
              __privateGet(this, _subscriptionManager).subscriptions.delete(querySetId);
            } else {
              stdbLogger(
                "error",
                `Received SubscriptionError for unknown querySetId ${querySetId}:`,
                error
              );
            }
            break;
          }
          case "TransactionUpdate": {
            const event = {
              id: __privateMethod(this, _DbConnectionImpl2_instances, nextEventId_fn).call(this),
              tag: "Transaction"
            };
            const eventContext = __privateMethod(this, _DbConnectionImpl2_instances, makeEventContext_fn).call(this, event);
            const callbacks = __privateMethod(this, _DbConnectionImpl2_instances, applyTransactionUpdates_fn).call(this, eventContext, serverMessage.value);
            __privateMethod(this, _DbConnectionImpl2_instances, dispatchPendingCallbacks_fn).call(this, callbacks);
            break;
          }
          case "ReducerResult": {
            const { requestId, result } = serverMessage.value;
            if (result.tag === "Ok") {
              const reducerInfo = __privateGet(this, _reducerCallInfo).get(requestId);
              const eventId = __privateMethod(this, _DbConnectionImpl2_instances, nextEventId_fn).call(this);
              const event = reducerInfo ? {
                id: eventId,
                tag: "Reducer",
                value: {
                  timestamp: serverMessage.value.timestamp,
                  outcome: result,
                  reducer: {
                    name: reducerInfo.name,
                    args: reducerInfo.args
                  }
                }
              } : {
                id: eventId,
                tag: "Transaction"
              };
              const eventContext = __privateMethod(this, _DbConnectionImpl2_instances, makeEventContext_fn).call(this, event);
              const callbacks = __privateMethod(this, _DbConnectionImpl2_instances, applyTransactionUpdates_fn).call(this, eventContext, result.value.transactionUpdate);
              __privateMethod(this, _DbConnectionImpl2_instances, dispatchPendingCallbacks_fn).call(this, callbacks);
            }
            __privateGet(this, _reducerCallInfo).delete(requestId);
            const cb = __privateGet(this, _reducerCallbacks).get(requestId);
            __privateGet(this, _reducerCallbacks).delete(requestId);
            cb?.(result);
            break;
          }
          case "ProcedureResult": {
            const { status, requestId } = serverMessage.value;
            const result = status.tag === "Returned" ? { tag: "Ok", value: status.value } : { tag: "Err", value: status.value };
            const cb = __privateGet(this, _procedureCallbacks).get(requestId);
            __privateGet(this, _procedureCallbacks).delete(requestId);
            cb?.(result);
            break;
          }
          case "OneOffQueryResult": {
            stdbLogger(
              "warn",
              "Received OneOffQueryResult but SDK does not expose one-off query APIs yet."
            );
            break;
          }
          case "SubscribeBatchApplied": {
            __privateMethod(this, _DbConnectionImpl2_instances, applyReplayBatch_fn).call(this, serverMessage.value);
            break;
          }
        }
      }, processV2Message_fn = function(data) {
        const reader = __privateGet(this, _messageReader);
        reader.reset(data);
        let message;
        try {
          message = ServerMessage.deserialize(reader);
        } catch (cause) {
          __privateMethod(this, _DbConnectionImpl2_instances, handleProtocolError_fn).call(this, cause);
          return;
        }
        __privateMethod(this, _DbConnectionImpl2_instances, processServerMessage_fn).call(this, message);
      }, processMessage_fn = function(data) {
        if (__privateGet(this, _negotiatedWsProtocol) !== V3_WS_PROTOCOL) {
          __privateMethod(this, _DbConnectionImpl2_instances, processV2Message_fn).call(this, data);
          return;
        }
        let dispatching = false;
        const generation = __privateGet(this, _socketGeneration);
        try {
          forEachServerMessageV3(__privateGet(this, _messageReader), data, (serverMessage) => {
            if (generation !== __privateGet(this, _socketGeneration)) return;
            dispatching = true;
            __privateMethod(this, _DbConnectionImpl2_instances, processServerMessage_fn).call(this, serverMessage);
            dispatching = false;
          });
        } catch (cause) {
          if (dispatching) throw cause;
          __privateMethod(this, _DbConnectionImpl2_instances, handleProtocolError_fn).call(this, cause);
        }
      }, /**
       * End the connection over a server message that could not be decoded or
       * applied. A retry would not fix it, so this never reconnects. The error
       * goes to `onConnectError` if the connection was not yet established, and
       * to `onDisconnect` otherwise.
       */
      handleProtocolError_fn = function(cause) {
        stdbLogger("error", "Failed to process a server message", cause);
        const error = new WebSocketProtocolError("Invalid server message", {
          cause
        });
        if (__privateGet(this, _socketEstablished)) __privateMethod(this, _DbConnectionImpl2_instances, handleConnectionLoss_fn).call(this, error);
        else __privateMethod(this, _DbConnectionImpl2_instances, handleAttemptFailure_fn).call(this, error);
      }, /**
       * Handles WebSocket onMessage event.
       * @param wsMessage MessageEvent object.
       */
      handleOnMessage_fn = function(wsMessage) {
        __privateGet(this, _inboundQueue).push(wsMessage.data);
        if (__privateGet(this, _isDrainingInboundQueue)) {
          return;
        }
        __privateSet(this, _isDrainingInboundQueue, true);
        try {
          while (__privateGet(this, _inboundQueueOffset) < __privateGet(this, _inboundQueue).length) {
            const data = __privateGet(this, _inboundQueue)[__privateGet(this, _inboundQueueOffset)];
            __privateSet(this, _inboundQueueOffset, __privateGet(this, _inboundQueueOffset) + 1);
            if (data) {
              __privateMethod(this, _DbConnectionImpl2_instances, processMessage_fn).call(this, data);
            }
          }
        } catch (e) {
          __privateMethod(this, _DbConnectionImpl2_instances, handleProtocolError_fn).call(this, e);
        } finally {
          if (__privateGet(this, _inboundQueueOffset) >= __privateGet(this, _inboundQueue).length) {
            __privateGet(this, _inboundQueue).length = 0;
          } else if (__privateGet(this, _inboundQueueOffset) > 0) {
            __privateSet(this, _inboundQueue, __privateGet(this, _inboundQueue).slice(__privateGet(this, _inboundQueueOffset)));
          }
          __privateSet(this, _inboundQueueOffset, 0);
          __privateSet(this, _isDrainingInboundQueue, false);
        }
      }, callReducerWithEncodedName_fn = function(reducerName, encodedReducerName, argsBuffer, reducerArgs) {
        const rejected = __privateMethod(this, _DbConnectionImpl2_instances, rejectCallIfDisconnected_fn).call(this);
        if (rejected) {
          return Promise.reject(rejected);
        }
        const { promise, resolve, reject } = createDeferred();
        const requestId = __privateGet(this, _getNextRequestId).call(this);
        __privateMethod(this, _DbConnectionImpl2_instances, sendCallReducerMessage_fn).call(this, requestId, encodedReducerName, argsBuffer);
        if (reducerArgs) {
          __privateGet(this, _reducerCallInfo).set(requestId, {
            name: reducerName,
            args: reducerArgs
          });
        }
        __privateGet(this, _pendingCallRejecters).set(requestId, reject);
        __privateGet(this, _reducerCallbacks).set(requestId, (result) => {
          __privateGet(this, _pendingCallRejecters).delete(requestId);
          if (result.tag === "Ok" || result.tag === "OkEmpty") {
            resolve();
          } else {
            if (result.tag === "Err") {
              const reader = new BinaryReader(result.value);
              const errorString = reader.readString();
              reject(new SenderError(errorString));
            } else if (result.tag === "InternalError") {
              reject(new InternalError(result.value));
            } else {
              reject(new Error("Unexpected reducer result"));
            }
          }
        });
        return promise;
      }, callReducerGeneric_fn = function(reducerName, argsBuffer, reducerArgs) {
        const rejected = __privateMethod(this, _DbConnectionImpl2_instances, rejectCallIfDisconnected_fn).call(this);
        if (rejected) {
          return Promise.reject(rejected);
        }
        const { promise, resolve, reject } = createDeferred();
        const requestId = __privateGet(this, _getNextRequestId).call(this);
        const message = ClientMessage.CallReducer({
          reducer: reducerName,
          args: argsBuffer,
          requestId,
          flags: 0
        });
        __privateMethod(this, _DbConnectionImpl2_instances, sendMessage_fn).call(this, message);
        if (reducerArgs) {
          __privateGet(this, _reducerCallInfo).set(requestId, {
            name: reducerName,
            args: reducerArgs
          });
        }
        __privateGet(this, _pendingCallRejecters).set(requestId, reject);
        __privateGet(this, _reducerCallbacks).set(requestId, (result) => {
          __privateGet(this, _pendingCallRejecters).delete(requestId);
          if (result.tag === "Ok" || result.tag === "OkEmpty") {
            resolve();
          } else {
            if (result.tag === "Err") {
              const reader = new BinaryReader(result.value);
              const errorString = reader.readString();
              reject(new SenderError(errorString));
            } else if (result.tag === "InternalError") {
              reject(new InternalError(result.value));
            } else {
              reject(new Error("Unexpected reducer result"));
            }
          }
        });
        return promise;
      }, callProcedureWithEncodedName_fn = function(procedureName, encodedProcedureName, argsBuffer) {
        const rejected = __privateMethod(this, _DbConnectionImpl2_instances, rejectCallIfDisconnected_fn).call(this);
        if (rejected) {
          return Promise.reject(rejected);
        }
        const { promise, resolve, reject } = createDeferred();
        const requestId = __privateGet(this, _getNextRequestId).call(this);
        __privateMethod(this, _DbConnectionImpl2_instances, sendCallProcedureMessage_fn).call(this, requestId, encodedProcedureName, argsBuffer);
        __privateGet(this, _pendingCallRejecters).set(requestId, reject);
        __privateGet(this, _procedureCallbacks).set(requestId, (result) => {
          __privateGet(this, _pendingCallRejecters).delete(requestId);
          if (result.tag === "Ok") {
            resolve(result.value);
          } else {
            reject(result.value);
          }
        });
        return promise;
      }, callProcedureGeneric_fn = function(procedureName, argsBuffer) {
        const rejected = __privateMethod(this, _DbConnectionImpl2_instances, rejectCallIfDisconnected_fn).call(this);
        if (rejected) {
          return Promise.reject(rejected);
        }
        const { promise, resolve, reject } = createDeferred();
        const requestId = __privateGet(this, _getNextRequestId).call(this);
        const message = ClientMessage.CallProcedure({
          procedure: procedureName,
          args: argsBuffer,
          requestId,
          // reserved for future use - 0 is the only valid value
          flags: 0
        });
        __privateMethod(this, _DbConnectionImpl2_instances, sendMessage_fn).call(this, message);
        __privateGet(this, _pendingCallRejecters).set(requestId, reject);
        __privateGet(this, _procedureCallbacks).set(requestId, (result) => {
          __privateGet(this, _pendingCallRejecters).delete(requestId);
          if (result.tag === "Ok") {
            resolve(result.value);
          } else {
            reject(result.value);
          }
        });
        return promise;
      }, _a14);
      ModuleContext = (_a15 = class {
        constructor() {
          __privateAdd(this, _ModuleContext_instances);
          __privateAdd(this, _compoundTypes, /* @__PURE__ */ new Map());
          /**
           * The global module definition that gets populated by calls to `reducer()` and lifecycle hooks.
           */
          __privateAdd(this, _moduleDef, {
            typespace: { types: [] },
            tables: [],
            reducers: [],
            types: [],
            rowLevelSecurity: [],
            schedules: [],
            outboxes: [],
            tableCachePolicies: [],
            procedures: [],
            views: [],
            viewPrimaryKeys: [],
            lifeCycleReducers: [],
            httpHandlers: [],
            httpRoutes: [],
            caseConversionPolicy: { tag: "SnakeCase" },
            explicitNames: {
              entries: []
            },
            submodules: [],
            environment: []
          });
        }
        get moduleDef() {
          return __privateGet(this, _moduleDef);
        }
        rawModuleDefV10() {
          const sections = [];
          const push = (s) => {
            if (s) sections.push(s);
          };
          const module = __privateGet(this, _moduleDef);
          push(module.typespace && { tag: "Typespace", value: module.typespace });
          push(module.types && { tag: "Types", value: module.types });
          push(module.tables && { tag: "Tables", value: module.tables });
          push(module.reducers && { tag: "Reducers", value: module.reducers });
          push(module.procedures && { tag: "Procedures", value: module.procedures });
          push(module.views && { tag: "Views", value: module.views });
          push(
            module.viewPrimaryKeys && {
              tag: "ViewPrimaryKeys",
              value: module.viewPrimaryKeys
            }
          );
          push(module.schedules && { tag: "Schedules", value: module.schedules });
          push(module.outboxes && { tag: "Outboxes", value: module.outboxes });
          push({ tag: "TableCachePolicies", value: module.tableCachePolicies });
          push(
            module.lifeCycleReducers && {
              tag: "LifeCycleReducers",
              value: module.lifeCycleReducers
            }
          );
          push(
            module.httpHandlers && {
              tag: "HttpHandlers",
              value: module.httpHandlers
            }
          );
          push(
            module.httpRoutes && {
              tag: "HttpRoutes",
              value: module.httpRoutes
            }
          );
          push(
            module.rowLevelSecurity && {
              tag: "RowLevelSecurity",
              value: module.rowLevelSecurity
            }
          );
          push(
            module.explicitNames && {
              tag: "ExplicitNames",
              value: module.explicitNames
            }
          );
          push(
            module.caseConversionPolicy && {
              tag: "CaseConversionPolicy",
              value: module.caseConversionPolicy
            }
          );
          push(
            module.submodules && {
              tag: "Submodules",
              value: module.submodules
            }
          );
          push({ tag: "Environment", value: module.environment });
          return { sections };
        }
        addSubmodule(submodule) {
          __privateGet(this, _moduleDef).submodules.push(submodule);
        }
        /**
         * Set the case conversion policy for this module.
         * Called by the settings mechanism.
         */
        setCaseConversionPolicy(policy) {
          __privateGet(this, _moduleDef).caseConversionPolicy = policy;
        }
        get typespace() {
          return __privateGet(this, _moduleDef).typespace;
        }
        /**
         * Resolves the actual type of a TypeBuilder by following its references until it reaches a non-ref type.
         * @param typespace The typespace to resolve types against.
         * @param typeBuilder The TypeBuilder to resolve.
         * @returns The resolved algebraic type.
         */
        resolveType(typeBuilder) {
          let ty = typeBuilder.algebraicType;
          while (ty.tag === "Ref") {
            ty = this.typespace.types[ty.value];
          }
          return ty;
        }
        /**
         * Adds a type to the module definition's typespace as a `Ref` if it is a named compound type (Product or Sum).
         * Otherwise, returns the type as is.
         * @param name
         * @param ty
         * @returns
         */
        registerTypesRecursively(typeBuilder) {
          if (typeBuilder instanceof ProductBuilder && !isUnit(typeBuilder) || typeBuilder instanceof SumBuilder || typeBuilder instanceof RowBuilder) {
            return __privateMethod(this, _ModuleContext_instances, registerCompoundTypeRecursively_fn).call(this, typeBuilder);
          } else if (typeBuilder instanceof OptionBuilder) {
            return new OptionBuilder(
              this.registerTypesRecursively(typeBuilder.value)
            );
          } else if (typeBuilder instanceof ResultBuilder) {
            return new ResultBuilder(
              this.registerTypesRecursively(typeBuilder.ok),
              this.registerTypesRecursively(typeBuilder.err)
            );
          } else if (typeBuilder instanceof ArrayBuilder) {
            return new ArrayBuilder(
              this.registerTypesRecursively(typeBuilder.element)
            );
          } else {
            return typeBuilder;
          }
        }
      }, _compoundTypes = new WeakMap(), _moduleDef = new WeakMap(), _ModuleContext_instances = new WeakSet(), registerCompoundTypeRecursively_fn = function(typeBuilder) {
        const ty = typeBuilder.algebraicType;
        const name = typeBuilder.typeName;
        if (name === void 0) {
          throw new Error(
            `Missing type name for ${typeBuilder.constructor.name ?? "TypeBuilder"} ${JSON.stringify(typeBuilder)}`
          );
        }
        let r = __privateGet(this, _compoundTypes).get(ty);
        if (r != null) {
          return r;
        }
        const newTy = typeBuilder instanceof RowBuilder || typeBuilder instanceof ProductBuilder ? {
          tag: "Product",
          value: { elements: [] }
        } : {
          tag: "Sum",
          value: { variants: [] }
        };
        r = new RefBuilder(__privateGet(this, _moduleDef).typespace.types.length);
        __privateGet(this, _moduleDef).typespace.types.push(newTy);
        __privateGet(this, _compoundTypes).set(ty, r);
        if (typeBuilder instanceof RowBuilder) {
          for (const [name2, elem] of Object.entries(typeBuilder.row)) {
            newTy.value.elements.push({
              name: name2,
              algebraicType: this.registerTypesRecursively(elem.typeBuilder).algebraicType
            });
          }
        } else if (typeBuilder instanceof ProductBuilder) {
          for (const [name2, elem] of Object.entries(typeBuilder.elements)) {
            newTy.value.elements.push({
              name: name2,
              algebraicType: this.registerTypesRecursively(elem).algebraicType
            });
          }
        } else if (typeBuilder instanceof SumBuilder) {
          for (const [name2, variant] of Object.entries(typeBuilder.variants)) {
            newTy.value.variants.push({
              name: name2,
              algebraicType: this.registerTypesRecursively(variant).algebraicType
            });
          }
        }
        __privateGet(this, _moduleDef).types.push({
          sourceName: splitName(name),
          ty: r.ref,
          customOrdering: true
        });
        return r;
      }, _a15);
      Tables = class {
        constructor(schemaType) {
          this.schemaType = schemaType;
        }
      };
      receiverModules = /* @__PURE__ */ new WeakMap();
      identityModules = /* @__PURE__ */ new WeakMap();
      AlgebraicType2 = t.enum("AlgebraicType", {
        Ref: t.u32(),
        get Sum() {
          return SumType2;
        },
        get Product() {
          return ProductType2;
        },
        get Array() {
          return AlgebraicType2;
        },
        String: t.unit(),
        Bool: t.unit(),
        I8: t.unit(),
        U8: t.unit(),
        I16: t.unit(),
        U16: t.unit(),
        I32: t.unit(),
        U32: t.unit(),
        I64: t.unit(),
        U64: t.unit(),
        I128: t.unit(),
        U128: t.unit(),
        I256: t.unit(),
        U256: t.unit(),
        F32: t.unit(),
        F64: t.unit()
      });
      CaseConversionPolicy = t.enum("CaseConversionPolicy", {
        None: t.unit(),
        SnakeCase: t.unit()
      });
      ExplicitNameEntry = t.enum("ExplicitNameEntry", {
        get Table() {
          return NameMapping;
        },
        get Function() {
          return NameMapping;
        },
        get Index() {
          return NameMapping;
        },
        get Namespace() {
          return NameMapping;
        }
      });
      ExplicitNames = t.object("ExplicitNames", {
        get entries() {
          return t.array(ExplicitNameEntry);
        }
      });
      FunctionVisibility = t.enum("FunctionVisibility", {
        Private: t.unit(),
        ClientCallable: t.unit()
      });
      HttpHeaderPair = t.object("HttpHeaderPair", {
        name: t.string(),
        value: t.byteArray()
      });
      HttpHeaders = t.object("HttpHeaders", {
        get entries() {
          return t.array(HttpHeaderPair);
        }
      });
      HttpMethod = t.enum("HttpMethod", {
        Get: t.unit(),
        Head: t.unit(),
        Post: t.unit(),
        Put: t.unit(),
        Delete: t.unit(),
        Connect: t.unit(),
        Options: t.unit(),
        Trace: t.unit(),
        Patch: t.unit(),
        Extension: t.string()
      });
      t.object("HttpRequest", {
        get method() {
          return HttpMethod;
        },
        get headers() {
          return HttpHeaders;
        },
        timeout: t.option(t.timeDuration()),
        uri: t.string(),
        get version() {
          return HttpVersion;
        }
      });
      t.object("HttpResponse", {
        get headers() {
          return HttpHeaders;
        },
        get version() {
          return HttpVersion;
        },
        code: t.u16()
      });
      HttpVersion = t.enum("HttpVersion", {
        Http09: t.unit(),
        Http10: t.unit(),
        Http11: t.unit(),
        Http2: t.unit(),
        Http3: t.unit()
      });
      IndexType = t.enum("IndexType", {
        BTree: t.unit(),
        Hash: t.unit()
      });
      Lifecycle = t.enum("Lifecycle", {
        Init: t.unit(),
        OnConnect: t.unit(),
        OnDisconnect: t.unit()
      });
      MethodOrAny = t.enum("MethodOrAny", {
        Any: t.unit(),
        get Method() {
          return HttpMethod;
        }
      });
      MiscModuleExport = t.enum("MiscModuleExport", {
        get TypeAlias() {
          return TypeAlias;
        }
      });
      NameMapping = t.object("NameMapping", {
        sourceName: t.string(),
        canonicalName: t.string()
      });
      ProductType2 = t.object("ProductType", {
        get elements() {
          return t.array(ProductTypeElement);
        }
      });
      ProductTypeElement = t.object("ProductTypeElement", {
        name: t.option(t.string()),
        get algebraicType() {
          return AlgebraicType2;
        }
      });
      RawColumnDefV8 = t.object("RawColumnDefV8", {
        colName: t.string(),
        get colType() {
          return AlgebraicType2;
        }
      });
      RawColumnDefaultValueV10 = t.object("RawColumnDefaultValueV10", {
        colId: t.u16(),
        value: t.byteArray()
      });
      RawColumnDefaultValueV9 = t.object("RawColumnDefaultValueV9", {
        table: t.string(),
        colId: t.u16(),
        value: t.byteArray()
      });
      RawConstraintDataV9 = t.enum("RawConstraintDataV9", {
        get Unique() {
          return RawUniqueConstraintDataV9;
        }
      });
      RawConstraintDefV10 = t.object("RawConstraintDefV10", {
        sourceName: t.option(t.string()),
        get data() {
          return RawConstraintDataV9;
        }
      });
      RawConstraintDefV8 = t.object("RawConstraintDefV8", {
        constraintName: t.string(),
        constraints: t.u8(),
        columns: t.array(t.u16())
      });
      RawConstraintDefV9 = t.object("RawConstraintDefV9", {
        name: t.option(t.string()),
        get data() {
          return RawConstraintDataV9;
        }
      });
      RawEnvVarTypeV10 = t.enum("RawEnvVarTypeV10", {
        String: t.unit(),
        StringLiteral: t.string(),
        Union: t.array(t.string())
      });
      RawEnvironmentDeclarationV10 = t.object(
        "RawEnvironmentDeclarationV10",
        {
          name: t.string(),
          get ty() {
            return RawEnvVarTypeV10;
          },
          optional: t.bool()
        }
      );
      RawHttpHandlerDefV10 = t.object("RawHttpHandlerDefV10", {
        sourceName: t.string()
      });
      RawHttpRouteDefV10 = t.object("RawHttpRouteDefV10", {
        handlerFunction: t.string(),
        get method() {
          return MethodOrAny;
        },
        path: t.string()
      });
      RawIndexAlgorithm = t.enum("RawIndexAlgorithm", {
        BTree: t.array(t.u16()),
        Hash: t.array(t.u16()),
        Direct: t.u16()
      });
      RawIndexDefV10 = t.object("RawIndexDefV10", {
        sourceName: t.option(t.string()),
        accessorName: t.option(t.string()),
        get algorithm() {
          return RawIndexAlgorithm;
        }
      });
      RawIndexDefV8 = t.object("RawIndexDefV8", {
        indexName: t.string(),
        isUnique: t.bool(),
        get indexType() {
          return IndexType;
        },
        columns: t.array(t.u16())
      });
      RawIndexDefV9 = t.object("RawIndexDefV9", {
        name: t.option(t.string()),
        accessorName: t.option(t.string()),
        get algorithm() {
          return RawIndexAlgorithm;
        }
      });
      RawLifeCycleReducerDefV10 = t.object(
        "RawLifeCycleReducerDefV10",
        {
          get lifecycleSpec() {
            return Lifecycle;
          },
          functionName: t.string()
        }
      );
      RawMiscModuleExportV9 = t.enum("RawMiscModuleExportV9", {
        get ColumnDefaultValue() {
          return RawColumnDefaultValueV9;
        },
        get Procedure() {
          return RawProcedureDefV9;
        },
        get View() {
          return RawViewDefV9;
        }
      });
      t.enum("RawModuleDef", {
        get V8BackCompat() {
          return RawModuleDefV8;
        },
        get V9() {
          return RawModuleDefV9;
        },
        get V10() {
          return RawModuleDefV10;
        }
      });
      RawModuleDefV10 = t.object("RawModuleDefV10", {
        get sections() {
          return t.array(RawModuleDefV10Section);
        }
      });
      RawModuleDefV10Section = t.enum("RawModuleDefV10Section", {
        get Typespace() {
          return Typespace;
        },
        get Types() {
          return t.array(RawTypeDefV10);
        },
        get Tables() {
          return t.array(RawTableDefV10);
        },
        get Reducers() {
          return t.array(RawReducerDefV10);
        },
        get Procedures() {
          return t.array(RawProcedureDefV10);
        },
        get Views() {
          return t.array(RawViewDefV10);
        },
        get Schedules() {
          return t.array(RawScheduleDefV10);
        },
        get LifeCycleReducers() {
          return t.array(RawLifeCycleReducerDefV10);
        },
        get RowLevelSecurity() {
          return t.array(RawRowLevelSecurityDefV9);
        },
        get CaseConversionPolicy() {
          return CaseConversionPolicy;
        },
        get ExplicitNames() {
          return ExplicitNames;
        },
        get HttpHandlers() {
          return t.array(RawHttpHandlerDefV10);
        },
        get HttpRoutes() {
          return t.array(RawHttpRouteDefV10);
        },
        get ViewPrimaryKeys() {
          return t.array(RawViewPrimaryKeyDefV10);
        },
        get Submodules() {
          return t.array(RawSubmoduleV10);
        },
        get Environment() {
          return t.array(RawEnvironmentDeclarationV10);
        },
        get Outboxes() {
          return t.array(RawOutboxDefV10);
        },
        get TableCachePolicies() {
          return t.array(RawTableCachePolicyV10);
        }
      });
      RawModuleDefV8 = t.object("RawModuleDefV8", {
        get typespace() {
          return Typespace;
        },
        get tables() {
          return t.array(TableDesc);
        },
        get reducers() {
          return t.array(ReducerDef);
        },
        get miscExports() {
          return t.array(MiscModuleExport);
        }
      });
      RawModuleDefV9 = t.object("RawModuleDefV9", {
        get typespace() {
          return Typespace;
        },
        get tables() {
          return t.array(RawTableDefV9);
        },
        get reducers() {
          return t.array(RawReducerDefV9);
        },
        get types() {
          return t.array(RawTypeDefV9);
        },
        get miscExports() {
          return t.array(RawMiscModuleExportV9);
        },
        get rowLevelSecurity() {
          return t.array(RawRowLevelSecurityDefV9);
        }
      });
      RawOutboxDefV10 = t.object("RawOutboxDefV10", {
        tableName: t.string(),
        remoteReducer: t.string(),
        targetColumn: t.u16(),
        argColumns: t.array(t.u16()),
        onResultReducer: t.option(t.string()),
        signatureHash: t.u256()
      });
      RawProcedureDefV10 = t.object("RawProcedureDefV10", {
        sourceName: t.string(),
        get params() {
          return ProductType2;
        },
        get returnType() {
          return AlgebraicType2;
        },
        get visibility() {
          return FunctionVisibility;
        }
      });
      RawProcedureDefV9 = t.object("RawProcedureDefV9", {
        name: t.string(),
        get params() {
          return ProductType2;
        },
        get returnType() {
          return AlgebraicType2;
        }
      });
      RawReducerDefV10 = t.object("RawReducerDefV10", {
        sourceName: t.string(),
        get params() {
          return ProductType2;
        },
        get visibility() {
          return FunctionVisibility;
        },
        get okReturnType() {
          return AlgebraicType2;
        },
        get errReturnType() {
          return AlgebraicType2;
        }
      });
      RawReducerDefV9 = t.object("RawReducerDefV9", {
        name: t.string(),
        get params() {
          return ProductType2;
        },
        get lifecycle() {
          return t.option(Lifecycle);
        }
      });
      RawRowLevelSecurityDefV9 = t.object("RawRowLevelSecurityDefV9", {
        sql: t.string()
      });
      RawScheduleDefV10 = t.object("RawScheduleDefV10", {
        sourceName: t.option(t.string()),
        tableName: t.string(),
        scheduleAtCol: t.u16(),
        functionName: t.string()
      });
      RawScheduleDefV9 = t.object("RawScheduleDefV9", {
        name: t.option(t.string()),
        reducerName: t.string(),
        scheduledAtColumn: t.u16()
      });
      RawScopedTypeNameV10 = t.object("RawScopedTypeNameV10", {
        scope: t.array(t.string()),
        sourceName: t.string()
      });
      RawScopedTypeNameV9 = t.object("RawScopedTypeNameV9", {
        scope: t.array(t.string()),
        name: t.string()
      });
      RawSequenceDefV10 = t.object("RawSequenceDefV10", {
        sourceName: t.option(t.string()),
        column: t.u16(),
        start: t.option(t.i128()),
        minValue: t.option(t.i128()),
        maxValue: t.option(t.i128()),
        increment: t.i128()
      });
      RawSequenceDefV8 = t.object("RawSequenceDefV8", {
        sequenceName: t.string(),
        colPos: t.u16(),
        increment: t.i128(),
        start: t.option(t.i128()),
        minValue: t.option(t.i128()),
        maxValue: t.option(t.i128()),
        allocated: t.i128()
      });
      RawSequenceDefV9 = t.object("RawSequenceDefV9", {
        name: t.option(t.string()),
        column: t.u16(),
        start: t.option(t.i128()),
        minValue: t.option(t.i128()),
        maxValue: t.option(t.i128()),
        increment: t.i128()
      });
      RawSubmoduleV10 = t.object("RawSubmoduleV10", {
        namespace: t.string(),
        get module() {
          return RawModuleDefV10;
        }
      });
      RawTableCachePolicyV10 = t.object("RawTableCachePolicyV10", {
        tableName: t.string(),
        get policy() {
          return TableCachePolicy;
        }
      });
      RawTableDefV10 = t.object("RawTableDefV10", {
        sourceName: t.string(),
        productTypeRef: t.u32(),
        primaryKey: t.array(t.u16()),
        get indexes() {
          return t.array(RawIndexDefV10);
        },
        get constraints() {
          return t.array(RawConstraintDefV10);
        },
        get sequences() {
          return t.array(RawSequenceDefV10);
        },
        get tableType() {
          return TableType;
        },
        get tableAccess() {
          return TableAccess;
        },
        get defaultValues() {
          return t.array(RawColumnDefaultValueV10);
        },
        isEvent: t.bool()
      });
      RawTableDefV8 = t.object("RawTableDefV8", {
        tableName: t.string(),
        get columns() {
          return t.array(RawColumnDefV8);
        },
        get indexes() {
          return t.array(RawIndexDefV8);
        },
        get constraints() {
          return t.array(RawConstraintDefV8);
        },
        get sequences() {
          return t.array(RawSequenceDefV8);
        },
        tableType: t.string(),
        tableAccess: t.string(),
        scheduled: t.option(t.string())
      });
      RawTableDefV9 = t.object("RawTableDefV9", {
        name: t.string(),
        productTypeRef: t.u32(),
        primaryKey: t.array(t.u16()),
        get indexes() {
          return t.array(RawIndexDefV9);
        },
        get constraints() {
          return t.array(RawConstraintDefV9);
        },
        get sequences() {
          return t.array(RawSequenceDefV9);
        },
        get schedule() {
          return t.option(RawScheduleDefV9);
        },
        get tableType() {
          return TableType;
        },
        get tableAccess() {
          return TableAccess;
        }
      });
      RawTypeDefV10 = t.object("RawTypeDefV10", {
        get sourceName() {
          return RawScopedTypeNameV10;
        },
        ty: t.u32(),
        customOrdering: t.bool()
      });
      RawTypeDefV9 = t.object("RawTypeDefV9", {
        get name() {
          return RawScopedTypeNameV9;
        },
        ty: t.u32(),
        customOrdering: t.bool()
      });
      RawUniqueConstraintDataV9 = t.object(
        "RawUniqueConstraintDataV9",
        {
          columns: t.array(t.u16())
        }
      );
      RawViewDefV10 = t.object("RawViewDefV10", {
        sourceName: t.string(),
        index: t.u32(),
        isPublic: t.bool(),
        isAnonymous: t.bool(),
        get params() {
          return ProductType2;
        },
        get returnType() {
          return AlgebraicType2;
        }
      });
      RawViewDefV9 = t.object("RawViewDefV9", {
        name: t.string(),
        index: t.u32(),
        isPublic: t.bool(),
        isAnonymous: t.bool(),
        get params() {
          return ProductType2;
        },
        get returnType() {
          return AlgebraicType2;
        }
      });
      RawViewPrimaryKeyDefV10 = t.object("RawViewPrimaryKeyDefV10", {
        viewSourceName: t.string(),
        columns: t.array(t.string())
      });
      ReducerDef = t.object("ReducerDef", {
        name: t.string(),
        get args() {
          return t.array(ProductTypeElement);
        }
      });
      SumType2 = t.object("SumType", {
        get variants() {
          return t.array(SumTypeVariant);
        }
      });
      SumTypeVariant = t.object("SumTypeVariant", {
        name: t.option(t.string()),
        get algebraicType() {
          return AlgebraicType2;
        }
      });
      TableAccess = t.enum("TableAccess", {
        Public: t.unit(),
        Private: t.unit()
      });
      TableCachePolicy = t.enum("TableCachePolicy", {
        RequiredInMemory: t.unit(),
        RequiredOnDisk: t.unit(),
        NoRequirement: t.unit()
      });
      TableDesc = t.object("TableDesc", {
        get schema() {
          return RawTableDefV8;
        },
        data: t.u32()
      });
      TableType = t.enum("TableType", {
        System: t.unit(),
        User: t.unit()
      });
      TypeAlias = t.object("TypeAlias", {
        name: t.string(),
        ty: t.u32()
      });
      Typespace = t.object("Typespace", {
        get types() {
          return t.array(AlgebraicType2);
        }
      });
      t.enum("ViewResultHeader", {
        RowData: t.unit(),
        RawSql: t.string()
      });
      Reducers = class {
        constructor(handles) {
          __publicField(this, "reducersType");
          this.reducersType = reducersToSchema(handles);
        }
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/add_circle_reducer.ts
  var add_circle_reducer_default;
  var init_add_circle_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/add_circle_reducer.ts"() {
      init_index_browser();
      add_circle_reducer_default = {
        radius: t.u32()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/add_event_reducer.ts
  var add_event_reducer_default;
  var init_add_event_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/add_event_reducer.ts"() {
      init_index_browser();
      add_event_reducer_default = {
        text: t.string()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/add_rectangle_reducer.ts
  var add_rectangle_reducer_default;
  var init_add_rectangle_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/add_rectangle_reducer.ts"() {
      init_index_browser();
      add_rectangle_reducer_default = {
        width: t.u32(),
        height: t.u32()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/admin_delete_row_reducer.ts
  var admin_delete_row_reducer_default;
  var init_admin_delete_row_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/admin_delete_row_reducer.ts"() {
      init_index_browser();
      admin_delete_row_reducer_default = {
        table: t.string(),
        key: t.string()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/admin_edit_row_reducer.ts
  var admin_edit_row_reducer_default;
  var init_admin_edit_row_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/admin_edit_row_reducer.ts"() {
      init_index_browser();
      admin_edit_row_reducer_default = {
        table: t.string(),
        key: t.string(),
        changes: t.string()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/admin_set_ability_enabled_reducer.ts
  var admin_set_ability_enabled_reducer_default;
  var init_admin_set_ability_enabled_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/admin_set_ability_enabled_reducer.ts"() {
      init_index_browser();
      admin_set_ability_enabled_reducer_default = {
        abilityCode: t.string(),
        enabled: t.bool()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/admin_set_world_rules_reducer.ts
  var admin_set_world_rules_reducer_default;
  var init_admin_set_world_rules_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/admin_set_world_rules_reducer.ts"() {
      init_index_browser();
      admin_set_world_rules_reducer_default = {
        waveSpawnCount: t.u32(),
        bossesEnabled: t.bool(),
        respawnEnabled: t.bool(),
        damageMultiplierPercent: t.u32()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/admin_spawn_extra_wave_reducer.ts
  var admin_spawn_extra_wave_reducer_default;
  var init_admin_spawn_extra_wave_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/admin_spawn_extra_wave_reducer.ts"() {
      admin_spawn_extra_wave_reducer_default = {};
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/attack_monster_reducer.ts
  var attack_monster_reducer_default;
  var init_attack_monster_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/attack_monster_reducer.ts"() {
      init_index_browser();
      attack_monster_reducer_default = {
        monsterId: t.u64()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/bootstrap_world_stream_admin_reducer.ts
  var bootstrap_world_stream_admin_reducer_default;
  var init_bootstrap_world_stream_admin_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/bootstrap_world_stream_admin_reducer.ts"() {
      init_index_browser();
      bootstrap_world_stream_admin_reducer_default = {
        suppliedKey: t.string()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/cast_ability_reducer.ts
  var cast_ability_reducer_default;
  var init_cast_ability_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/cast_ability_reducer.ts"() {
      init_index_browser();
      cast_ability_reducer_default = {
        abilityCode: t.string(),
        monsterId: t.u64()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/delete_disk_shape_from_json_reducer.ts
  var delete_disk_shape_from_json_reducer_default;
  var init_delete_disk_shape_from_json_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/delete_disk_shape_from_json_reducer.ts"() {
      init_index_browser();
      delete_disk_shape_from_json_reducer_default = {
        sourceKey: t.string()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/enter_world_reducer.ts
  var enter_world_reducer_default;
  var init_enter_world_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/enter_world_reducer.ts"() {
      init_index_browser();
      enter_world_reducer_default = {
        name: t.string(),
        className: t.string()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/initialize_admin_editor_reducer.ts
  var initialize_admin_editor_reducer_default;
  var init_initialize_admin_editor_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/initialize_admin_editor_reducer.ts"() {
      initialize_admin_editor_reducer_default = {};
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/learn_ability_reducer.ts
  var learn_ability_reducer_default;
  var init_learn_ability_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/learn_ability_reducer.ts"() {
      init_index_browser();
      learn_ability_reducer_default = {
        abilityCode: t.string()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/log_mmo_events_reducer.ts
  var log_mmo_events_reducer_default;
  var init_log_mmo_events_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/log_mmo_events_reducer.ts"() {
      log_mmo_events_reducer_default = {};
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/log_shapes_reducer.ts
  var log_shapes_reducer_default;
  var init_log_shapes_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/log_shapes_reducer.ts"() {
      log_shapes_reducer_default = {};
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/log_world_commands_reducer.ts
  var log_world_commands_reducer_default;
  var init_log_world_commands_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/log_world_commands_reducer.ts"() {
      log_world_commands_reducer_default = {};
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/move_world_player_reducer.ts
  var move_world_player_reducer_default;
  var init_move_world_player_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/move_world_player_reducer.ts"() {
      init_index_browser();
      move_world_player_reducer_default = {
        x: t.i32(),
        y: t.i32()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/open_demo_rift_reducer.ts
  var open_demo_rift_reducer_default;
  var init_open_demo_rift_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/open_demo_rift_reducer.ts"() {
      open_demo_rift_reducer_default = {};
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/rift_world_stream_delete_my_entity_reducer.ts
  var rift_world_stream_delete_my_entity_reducer_default;
  var init_rift_world_stream_delete_my_entity_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/rift_world_stream_delete_my_entity_reducer.ts"() {
      init_index_browser();
      rift_world_stream_delete_my_entity_reducer_default = {
        entityId: t.string()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/rift_world_stream_delete_world_entity_reducer.ts
  var rift_world_stream_delete_world_entity_reducer_default;
  var init_rift_world_stream_delete_world_entity_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/rift_world_stream_delete_world_entity_reducer.ts"() {
      init_index_browser();
      rift_world_stream_delete_world_entity_reducer_default = {
        entityId: t.string()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/rift_world_stream_join_world_reducer.ts
  var rift_world_stream_join_world_reducer_default;
  var init_rift_world_stream_join_world_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/rift_world_stream_join_world_reducer.ts"() {
      init_index_browser();
      rift_world_stream_join_world_reducer_default = {
        displayName: t.string(),
        scene: t.string(),
        chunkX: t.i32(),
        chunkY: t.i32(),
        x: t.f32(),
        y: t.f32(),
        z: t.f32(),
        yaw: t.f32()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/rift_world_stream_leave_world_reducer.ts
  var rift_world_stream_leave_world_reducer_default;
  var init_rift_world_stream_leave_world_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/rift_world_stream_leave_world_reducer.ts"() {
      rift_world_stream_leave_world_reducer_default = {};
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/rift_world_stream_remove_chunk_reducer.ts
  var rift_world_stream_remove_chunk_reducer_default;
  var init_rift_world_stream_remove_chunk_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/rift_world_stream_remove_chunk_reducer.ts"() {
      init_index_browser();
      rift_world_stream_remove_chunk_reducer_default = {
        scene: t.string()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/rift_world_stream_set_chunk_reducer.ts
  var rift_world_stream_set_chunk_reducer_default;
  var init_rift_world_stream_set_chunk_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/rift_world_stream_set_chunk_reducer.ts"() {
      init_index_browser();
      rift_world_stream_set_chunk_reducer_default = {
        scene: t.string(),
        x: t.i32(),
        y: t.i32(),
        width: t.f32(),
        depth: t.f32(),
        assetPath: t.string(),
        enabled: t.bool()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/rift_world_stream_update_my_position_reducer.ts
  var rift_world_stream_update_my_position_reducer_default;
  var init_rift_world_stream_update_my_position_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/rift_world_stream_update_my_position_reducer.ts"() {
      init_index_browser();
      rift_world_stream_update_my_position_reducer_default = {
        scene: t.string(),
        chunkX: t.i32(),
        chunkY: t.i32(),
        x: t.f32(),
        y: t.f32(),
        z: t.f32(),
        yaw: t.f32(),
        sequence: t.u64()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/rift_world_stream_upsert_my_entity_reducer.ts
  var rift_world_stream_upsert_my_entity_reducer_default;
  var init_rift_world_stream_upsert_my_entity_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/rift_world_stream_upsert_my_entity_reducer.ts"() {
      init_index_browser();
      rift_world_stream_upsert_my_entity_reducer_default = {
        entityId: t.string(),
        scene: t.string(),
        chunkX: t.i32(),
        chunkY: t.i32(),
        kind: t.string(),
        archetype: t.string(),
        x: t.f32(),
        y: t.f32(),
        z: t.f32(),
        yaw: t.f32(),
        stateJson: t.string()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/rift_world_stream_upsert_world_entity_reducer.ts
  var rift_world_stream_upsert_world_entity_reducer_default;
  var init_rift_world_stream_upsert_world_entity_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/rift_world_stream_upsert_world_entity_reducer.ts"() {
      init_index_browser();
      rift_world_stream_upsert_world_entity_reducer_default = {
        entityId: t.string(),
        scene: t.string(),
        chunkX: t.i32(),
        chunkY: t.i32(),
        kind: t.string(),
        archetype: t.string(),
        x: t.f32(),
        y: t.f32(),
        z: t.f32(),
        yaw: t.f32(),
        stateJson: t.string()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/upsert_disk_shape_from_json_reducer.ts
  var upsert_disk_shape_from_json_reducer_default;
  var init_upsert_disk_shape_from_json_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/upsert_disk_shape_from_json_reducer.ts"() {
      init_index_browser();
      upsert_disk_shape_from_json_reducer_default = {
        sourceKey: t.string(),
        sourceHash: t.string(),
        shapeType: t.string(),
        radius: t.u32(),
        width: t.u32(),
        height: t.u32()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/send_rift_chat_reducer.ts
  var send_rift_chat_reducer_default;
  var init_send_rift_chat_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/send_rift_chat_reducer.ts"() {
      init_index_browser();
      send_rift_chat_reducer_default = {
        text: t.string()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/ability_definition_table.ts
  var ability_definition_table_default;
  var init_ability_definition_table = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/ability_definition_table.ts"() {
      init_index_browser();
      ability_definition_table_default = t.row({
        id: t.u32().primaryKey(),
        code: t.string(),
        name: t.string(),
        description: t.string(),
        power: t.u32(),
        requiredLevel: t.u32().name("required_level"),
        enabled: t.bool(),
        isHealing: t.bool().name("is_healing")
      });
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/disk_event_table.ts
  var disk_event_table_default;
  var init_disk_event_table = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/disk_event_table.ts"() {
      init_index_browser();
      disk_event_table_default = t.row({
        id: t.u64().primaryKey(),
        text: t.string()
      });
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/types.ts
  var AbilityDefinition, AbilityLearnedPayload, AbilityToggledPayload, AbilityUsedPayload, CircleShape, DiskEvent, DiskShape, DiskShapeSourceLink, ExtraWaveSpawnedPayload, InventoryItem, LootDroppedPayload, MmoEventData, MmoEventLog, Monster, MonsterDefeatedPayload, PlayerAbility, PlayerCharacter, RectShape, RiftChat, RiftClosedPayload, RiftInstance, ShapeData, WorldAdminSettings, WorldCommandData, WorldCommandLog, WorldRulesChangedPayload;
  var init_types = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/types.ts"() {
      init_index_browser();
      AbilityDefinition = t.object("AbilityDefinition", {
        id: t.u32(),
        code: t.string(),
        name: t.string(),
        description: t.string(),
        power: t.u32(),
        requiredLevel: t.u32(),
        enabled: t.bool(),
        isHealing: t.bool()
      });
      AbilityLearnedPayload = t.object("AbilityLearnedPayload", {
        abilityCode: t.string(),
        abilityName: t.string()
      });
      AbilityToggledPayload = t.object("AbilityToggledPayload", {
        abilityCode: t.string(),
        enabled: t.bool()
      });
      AbilityUsedPayload = t.object("AbilityUsedPayload", {
        abilityCode: t.string(),
        abilityName: t.string(),
        monsterId: t.u64(),
        effect: t.u32(),
        healed: t.bool()
      });
      CircleShape = t.object("CircleShape", {
        radius: t.u32()
      });
      DiskEvent = t.object("DiskEvent", {
        id: t.u64(),
        text: t.string()
      });
      DiskShape = t.object("DiskShape", {
        id: t.u64(),
        get data() {
          return ShapeData;
        }
      });
      DiskShapeSourceLink = t.object("DiskShapeSourceLink", {
        sourceKey: t.string(),
        sourceHash: t.string(),
        shapeId: t.u64(),
        owner: t.identity()
      });
      ExtraWaveSpawnedPayload = t.object("ExtraWaveSpawnedPayload", {
        riftId: t.u64(),
        spawnedCount: t.u32(),
        bossSpawned: t.bool()
      });
      InventoryItem = t.object("InventoryItem", {
        id: t.u64(),
        owner: t.identity(),
        name: t.string(),
        rarity: t.string(),
        power: t.u32()
      });
      LootDroppedPayload = t.object("LootDroppedPayload", {
        ownerName: t.string(),
        itemName: t.string(),
        rarity: t.string(),
        power: t.u32()
      });
      MmoEventData = t.enum("MmoEventData", {
        get MonsterDefeated() {
          return MonsterDefeatedPayload;
        },
        get LootDropped() {
          return LootDroppedPayload;
        },
        get RiftClosed() {
          return RiftClosedPayload;
        }
      });
      MmoEventLog = t.object("MmoEventLog", {
        id: t.u64(),
        kind: t.string(),
        message: t.string(),
        get data() {
          return MmoEventData;
        }
      });
      Monster = t.object("Monster", {
        id: t.u64(),
        riftId: t.u64(),
        name: t.string(),
        level: t.u32(),
        health: t.u32(),
        maxHealth: t.u32(),
        experienceReward: t.u32(),
        x: t.i32(),
        y: t.i32(),
        isBoss: t.bool(),
        isAlive: t.bool()
      });
      MonsterDefeatedPayload = t.object("MonsterDefeatedPayload", {
        monsterId: t.u64(),
        name: t.string(),
        experienceReward: t.u32(),
        goldReward: t.u64()
      });
      PlayerAbility = t.object("PlayerAbility", {
        id: t.u64(),
        owner: t.identity(),
        abilityCode: t.string(),
        rank: t.u32()
      });
      PlayerCharacter = t.object("PlayerCharacter", {
        identity: t.identity(),
        name: t.string(),
        className: t.string(),
        level: t.u32(),
        experience: t.u32(),
        health: t.u32(),
        maxHealth: t.u32(),
        gold: t.u64(),
        x: t.i32(),
        y: t.i32()
      });
      RectShape = t.object("RectShape", {
        width: t.u32(),
        height: t.u32()
      });
      RiftChat = t.object("RiftChat", {
        id: t.u64(),
        sender: t.identity(),
        text: t.string(),
        at: t.timestamp()
      });
      RiftClosedPayload = t.object("RiftClosedPayload", {
        riftId: t.u64(),
        name: t.string()
      });
      RiftInstance = t.object("RiftInstance", {
        id: t.u64(),
        name: t.string(),
        x: t.i32(),
        y: t.i32(),
        isActive: t.bool()
      });
      ShapeData = t.enum("ShapeData", {
        get Circle() {
          return CircleShape;
        },
        get Rectangle() {
          return RectShape;
        }
      });
      WorldAdminSettings = t.object("WorldAdminSettings", {
        id: t.u32(),
        waveSpawnCount: t.u32(),
        bossesEnabled: t.bool(),
        respawnEnabled: t.bool(),
        abilityDamageMultiplierPercent: t.u32(),
        adminEditorVisible: t.bool()
      });
      WorldCommandData = t.enum("WorldCommandData", {
        get WorldRulesChanged() {
          return WorldRulesChangedPayload;
        },
        get AbilityToggled() {
          return AbilityToggledPayload;
        },
        get ExtraWaveSpawned() {
          return ExtraWaveSpawnedPayload;
        },
        get AbilityLearned() {
          return AbilityLearnedPayload;
        },
        get AbilityUsed() {
          return AbilityUsedPayload;
        }
      });
      WorldCommandLog = t.object("WorldCommandLog", {
        id: t.u64(),
        kind: t.string(),
        message: t.string(),
        get data() {
          return WorldCommandData;
        }
      });
      WorldRulesChangedPayload = t.object("WorldRulesChangedPayload", {
        waveSpawnCount: t.u32(),
        bossesEnabled: t.bool(),
        respawnEnabled: t.bool(),
        abilityDamageMultiplierPercent: t.u32()
      });
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/disk_shape_table.ts
  var disk_shape_table_default;
  var init_disk_shape_table = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/disk_shape_table.ts"() {
      init_index_browser();
      init_types();
      disk_shape_table_default = t.row({
        id: t.u64().primaryKey(),
        get data() {
          return ShapeData;
        }
      });
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/disk_shape_source_link_table.ts
  var disk_shape_source_link_table_default;
  var init_disk_shape_source_link_table = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/disk_shape_source_link_table.ts"() {
      init_index_browser();
      disk_shape_source_link_table_default = t.row({
        sourceKey: t.string().primaryKey().name("source_key"),
        sourceHash: t.string().name("source_hash"),
        shapeId: t.u64().name("shape_id"),
        owner: t.identity()
      });
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/inventory_item_table.ts
  var inventory_item_table_default;
  var init_inventory_item_table = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/inventory_item_table.ts"() {
      init_index_browser();
      inventory_item_table_default = t.row({
        id: t.u64().primaryKey(),
        owner: t.identity(),
        name: t.string(),
        rarity: t.string(),
        power: t.u32()
      });
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/mmo_event_log_table.ts
  var mmo_event_log_table_default;
  var init_mmo_event_log_table = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/mmo_event_log_table.ts"() {
      init_index_browser();
      init_types();
      mmo_event_log_table_default = t.row({
        id: t.u64().primaryKey(),
        kind: t.string(),
        message: t.string(),
        get data() {
          return MmoEventData;
        }
      });
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/monster_table.ts
  var monster_table_default;
  var init_monster_table = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/monster_table.ts"() {
      init_index_browser();
      monster_table_default = t.row({
        id: t.u64().primaryKey(),
        riftId: t.u64().name("rift_id"),
        name: t.string(),
        level: t.u32(),
        health: t.u32(),
        maxHealth: t.u32().name("max_health"),
        experienceReward: t.u32().name("experience_reward"),
        x: t.i32(),
        y: t.i32(),
        isBoss: t.bool().name("is_boss"),
        isAlive: t.bool().name("is_alive")
      });
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/player_ability_table.ts
  var player_ability_table_default;
  var init_player_ability_table = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/player_ability_table.ts"() {
      init_index_browser();
      player_ability_table_default = t.row({
        id: t.u64().primaryKey(),
        owner: t.identity(),
        abilityCode: t.string().name("ability_code"),
        rank: t.u32()
      });
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/player_character_table.ts
  var player_character_table_default;
  var init_player_character_table = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/player_character_table.ts"() {
      init_index_browser();
      player_character_table_default = t.row({
        identity: t.identity().primaryKey(),
        name: t.string(),
        className: t.string().name("class_name"),
        level: t.u32(),
        experience: t.u32(),
        health: t.u32(),
        maxHealth: t.u32().name("max_health"),
        gold: t.u64(),
        x: t.i32(),
        y: t.i32()
      });
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/rift_chat_table.ts
  var rift_chat_table_default;
  var init_rift_chat_table = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/rift_chat_table.ts"() {
      init_index_browser();
      rift_chat_table_default = t.row({
        id: t.u64().primaryKey(),
        sender: t.identity(),
        text: t.string(),
        at: t.timestamp()
      });
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/rift_instance_table.ts
  var rift_instance_table_default;
  var init_rift_instance_table = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/rift_instance_table.ts"() {
      init_index_browser();
      rift_instance_table_default = t.row({
        id: t.u64().primaryKey(),
        name: t.string(),
        x: t.i32(),
        y: t.i32(),
        isActive: t.bool().name("is_active")
      });
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/world_admin_settings_table.ts
  var world_admin_settings_table_default;
  var init_world_admin_settings_table = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/world_admin_settings_table.ts"() {
      init_index_browser();
      world_admin_settings_table_default = t.row({
        id: t.u32().primaryKey(),
        waveSpawnCount: t.u32().name("wave_spawn_count"),
        bossesEnabled: t.bool().name("bosses_enabled"),
        respawnEnabled: t.bool().name("respawn_enabled"),
        abilityDamageMultiplierPercent: t.u32().name("ability_damage_multiplier_percent"),
        adminEditorVisible: t.bool().name("admin_editor_visible")
      });
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/world_command_log_table.ts
  var world_command_log_table_default;
  var init_world_command_log_table = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/world_command_log_table.ts"() {
      init_index_browser();
      init_types();
      world_command_log_table_default = t.row({
        id: t.u64().primaryKey(),
        kind: t.string(),
        message: t.string(),
        get data() {
          return WorldCommandData;
        }
      });
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/WorldStream/world_player_table.ts
  var world_player_table_default;
  var init_world_player_table = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/WorldStream/world_player_table.ts"() {
      init_index_browser();
      world_player_table_default = t.row({
        identity: t.identity().primaryKey(),
        displayName: t.string().name("display_name"),
        scene: t.string(),
        chunkX: t.i32().name("chunk_x"),
        chunkY: t.i32().name("chunk_y"),
        x: t.f32(),
        y: t.f32(),
        z: t.f32(),
        yaw: t.f32(),
        sequence: t.u64(),
        updatedAt: t.timestamp().name("updated_at")
      });
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/WorldStream/world_chunk_table.ts
  var world_chunk_table_default;
  var init_world_chunk_table = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/WorldStream/world_chunk_table.ts"() {
      init_index_browser();
      world_chunk_table_default = t.row({
        scene: t.string().primaryKey(),
        x: t.i32(),
        y: t.i32(),
        width: t.f32(),
        depth: t.f32(),
        assetPath: t.string().name("asset_path"),
        enabled: t.bool(),
        revision: t.u64(),
        updatedAt: t.timestamp().name("updated_at")
      });
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/WorldStream/world_entity_table.ts
  var world_entity_table_default;
  var init_world_entity_table = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/WorldStream/world_entity_table.ts"() {
      init_index_browser();
      world_entity_table_default = t.row({
        entityId: t.string().primaryKey().name("entity_id"),
        owner: t.identity(),
        scene: t.string(),
        chunkX: t.i32().name("chunk_x"),
        chunkY: t.i32().name("chunk_y"),
        kind: t.string(),
        archetype: t.string(),
        x: t.f32(),
        y: t.f32(),
        z: t.f32(),
        yaw: t.f32(),
        stateJson: t.string().name("state_json"),
        revision: t.u64(),
        updatedAt: t.timestamp().name("updated_at")
      });
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/WorldStream/delete_my_entity_reducer.ts
  var delete_my_entity_reducer_default;
  var init_delete_my_entity_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/WorldStream/delete_my_entity_reducer.ts"() {
      init_index_browser();
      delete_my_entity_reducer_default = {
        entityId: t.string()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/WorldStream/delete_world_entity_reducer.ts
  var delete_world_entity_reducer_default;
  var init_delete_world_entity_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/WorldStream/delete_world_entity_reducer.ts"() {
      init_index_browser();
      delete_world_entity_reducer_default = {
        entityId: t.string()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/WorldStream/join_world_reducer.ts
  var join_world_reducer_default;
  var init_join_world_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/WorldStream/join_world_reducer.ts"() {
      init_index_browser();
      join_world_reducer_default = {
        displayName: t.string(),
        scene: t.string(),
        chunkX: t.i32(),
        chunkY: t.i32(),
        x: t.f32(),
        y: t.f32(),
        z: t.f32(),
        yaw: t.f32()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/WorldStream/leave_world_reducer.ts
  var leave_world_reducer_default;
  var init_leave_world_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/WorldStream/leave_world_reducer.ts"() {
      leave_world_reducer_default = {};
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/WorldStream/remove_chunk_reducer.ts
  var remove_chunk_reducer_default;
  var init_remove_chunk_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/WorldStream/remove_chunk_reducer.ts"() {
      init_index_browser();
      remove_chunk_reducer_default = {
        scene: t.string()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/WorldStream/set_chunk_reducer.ts
  var set_chunk_reducer_default;
  var init_set_chunk_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/WorldStream/set_chunk_reducer.ts"() {
      init_index_browser();
      set_chunk_reducer_default = {
        scene: t.string(),
        x: t.i32(),
        y: t.i32(),
        width: t.f32(),
        depth: t.f32(),
        assetPath: t.string(),
        enabled: t.bool()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/WorldStream/update_my_position_reducer.ts
  var update_my_position_reducer_default;
  var init_update_my_position_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/WorldStream/update_my_position_reducer.ts"() {
      init_index_browser();
      update_my_position_reducer_default = {
        scene: t.string(),
        chunkX: t.i32(),
        chunkY: t.i32(),
        x: t.f32(),
        y: t.f32(),
        z: t.f32(),
        yaw: t.f32(),
        sequence: t.u64()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/WorldStream/upsert_my_entity_reducer.ts
  var upsert_my_entity_reducer_default;
  var init_upsert_my_entity_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/WorldStream/upsert_my_entity_reducer.ts"() {
      init_index_browser();
      upsert_my_entity_reducer_default = {
        entityId: t.string(),
        scene: t.string(),
        chunkX: t.i32(),
        chunkY: t.i32(),
        kind: t.string(),
        archetype: t.string(),
        x: t.f32(),
        y: t.f32(),
        z: t.f32(),
        yaw: t.f32(),
        stateJson: t.string()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/WorldStream/upsert_world_entity_reducer.ts
  var upsert_world_entity_reducer_default;
  var init_upsert_world_entity_reducer = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/WorldStream/upsert_world_entity_reducer.ts"() {
      init_index_browser();
      upsert_world_entity_reducer_default = {
        entityId: t.string(),
        scene: t.string(),
        chunkX: t.i32(),
        chunkY: t.i32(),
        kind: t.string(),
        archetype: t.string(),
        x: t.f32(),
        y: t.f32(),
        z: t.f32(),
        yaw: t.f32(),
        stateJson: t.string()
      };
    }
  });

  // ../../samples/Game3D/WorldStreamClientBindings/index.ts
  function __withTableAccessorAliases(target, freeze = false) {
    const out = Object.create(Object.getPrototypeOf(target));
    Object.defineProperties(out, Object.getOwnPropertyDescriptors(target));
    for (const [deprecatedAccessor, targetAccessor] of Object.entries(tableAccessorAliases)) {
      if (deprecatedAccessor in out) {
        continue;
      }
      Object.defineProperty(out, deprecatedAccessor, {
        enumerable: true,
        configurable: false,
        get: () => out[targetAccessor]
      });
    }
    return freeze ? Object.freeze(out) : out;
  }
  var tablesSchema, reducersSchema, proceduresSchema, REMOTE_MODULE, tableAccessorAliases, __qb, tables, __reducerAccessors, reducers2, procedures2, SubscriptionBuilder, DbConnectionBuilder2, _DbConnection, DbConnection;
  var init_WorldStreamClientBindings = __esm({
    "../../samples/Game3D/WorldStreamClientBindings/index.ts"() {
      init_index_browser();
      init_add_circle_reducer();
      init_add_event_reducer();
      init_add_rectangle_reducer();
      init_admin_delete_row_reducer();
      init_admin_edit_row_reducer();
      init_admin_set_ability_enabled_reducer();
      init_admin_set_world_rules_reducer();
      init_admin_spawn_extra_wave_reducer();
      init_attack_monster_reducer();
      init_bootstrap_world_stream_admin_reducer();
      init_cast_ability_reducer();
      init_delete_disk_shape_from_json_reducer();
      init_enter_world_reducer();
      init_initialize_admin_editor_reducer();
      init_learn_ability_reducer();
      init_log_mmo_events_reducer();
      init_log_shapes_reducer();
      init_log_world_commands_reducer();
      init_move_world_player_reducer();
      init_open_demo_rift_reducer();
      init_rift_world_stream_delete_my_entity_reducer();
      init_rift_world_stream_delete_world_entity_reducer();
      init_rift_world_stream_join_world_reducer();
      init_rift_world_stream_leave_world_reducer();
      init_rift_world_stream_remove_chunk_reducer();
      init_rift_world_stream_set_chunk_reducer();
      init_rift_world_stream_update_my_position_reducer();
      init_rift_world_stream_upsert_my_entity_reducer();
      init_rift_world_stream_upsert_world_entity_reducer();
      init_upsert_disk_shape_from_json_reducer();
      init_send_rift_chat_reducer();
      init_ability_definition_table();
      init_disk_event_table();
      init_disk_shape_table();
      init_disk_shape_source_link_table();
      init_inventory_item_table();
      init_mmo_event_log_table();
      init_monster_table();
      init_player_ability_table();
      init_player_character_table();
      init_rift_chat_table();
      init_rift_instance_table();
      init_world_admin_settings_table();
      init_world_command_log_table();
      init_world_player_table();
      init_world_chunk_table();
      init_world_entity_table();
      init_delete_my_entity_reducer();
      init_delete_world_entity_reducer();
      init_join_world_reducer();
      init_leave_world_reducer();
      init_remove_chunk_reducer();
      init_set_chunk_reducer();
      init_update_my_position_reducer();
      init_upsert_my_entity_reducer();
      init_upsert_world_entity_reducer();
      tablesSchema = schema({
        abilityDefinition: table({
          name: "ability_definition",
          indexes: [
            { accessor: "Id", name: "ability_definition_id_idx_btree", algorithm: "btree", columns: [
              "id"
            ] }
          ],
          constraints: [
            { name: "ability_definition_id_key", constraint: "unique", columns: ["id"] }
          ]
        }, ability_definition_table_default),
        diskEvent: table({
          name: "disk_event",
          indexes: [
            { accessor: "Id", name: "disk_event_id_idx_btree", algorithm: "btree", columns: [
              "id"
            ] }
          ],
          constraints: [
            { name: "disk_event_id_key", constraint: "unique", columns: ["id"] }
          ]
        }, disk_event_table_default),
        diskShape: table({
          name: "disk_shape",
          indexes: [
            { accessor: "Id", name: "disk_shape_id_idx_btree", algorithm: "btree", columns: [
              "id"
            ] }
          ],
          constraints: [
            { name: "disk_shape_id_key", constraint: "unique", columns: ["id"] }
          ]
        }, disk_shape_table_default),
        diskShapeSourceLink: table({
          name: "disk_shape_source_link",
          indexes: [
            { accessor: "SourceKey", name: "disk_shape_source_link_source_key_idx_btree", algorithm: "btree", columns: [
              "sourceKey"
            ] }
          ],
          constraints: [
            { name: "disk_shape_source_link_source_key_key", constraint: "unique", columns: ["sourceKey"] }
          ]
        }, disk_shape_source_link_table_default),
        inventoryItem: table({
          name: "inventory_item",
          indexes: [
            { accessor: "Id", name: "inventory_item_id_idx_btree", algorithm: "btree", columns: [
              "id"
            ] }
          ],
          constraints: [
            { name: "inventory_item_id_key", constraint: "unique", columns: ["id"] }
          ]
        }, inventory_item_table_default),
        mmoEventLog: table({
          name: "mmo_event_log",
          indexes: [
            { accessor: "Id", name: "mmo_event_log_id_idx_btree", algorithm: "btree", columns: [
              "id"
            ] }
          ],
          constraints: [
            { name: "mmo_event_log_id_key", constraint: "unique", columns: ["id"] }
          ]
        }, mmo_event_log_table_default),
        monster: table({
          name: "monster",
          indexes: [
            { accessor: "Id", name: "monster_id_idx_btree", algorithm: "btree", columns: [
              "id"
            ] }
          ],
          constraints: [
            { name: "monster_id_key", constraint: "unique", columns: ["id"] }
          ]
        }, monster_table_default),
        playerAbility: table({
          name: "player_ability",
          indexes: [
            { accessor: "Id", name: "player_ability_id_idx_btree", algorithm: "btree", columns: [
              "id"
            ] }
          ],
          constraints: [
            { name: "player_ability_id_key", constraint: "unique", columns: ["id"] }
          ]
        }, player_ability_table_default),
        playerCharacter: table({
          name: "player_character",
          indexes: [
            { accessor: "Identity", name: "player_character_identity_idx_btree", algorithm: "btree", columns: [
              "identity"
            ] }
          ],
          constraints: [
            { name: "player_character_identity_key", constraint: "unique", columns: ["identity"] }
          ]
        }, player_character_table_default),
        riftChat: table({
          name: "rift_chat",
          indexes: [
            { accessor: "Id", name: "rift_chat_id_idx_btree", algorithm: "btree", columns: [
              "id"
            ] }
          ],
          constraints: [
            { name: "rift_chat_id_key", constraint: "unique", columns: ["id"] }
          ]
        }, rift_chat_table_default),
        riftInstance: table({
          name: "rift_instance",
          indexes: [
            { accessor: "Id", name: "rift_instance_id_idx_btree", algorithm: "btree", columns: [
              "id"
            ] }
          ],
          constraints: [
            { name: "rift_instance_id_key", constraint: "unique", columns: ["id"] }
          ]
        }, rift_instance_table_default),
        worldAdminSettings: table({
          name: "world_admin_settings",
          indexes: [
            { accessor: "Id", name: "world_admin_settings_id_idx_btree", algorithm: "btree", columns: [
              "id"
            ] }
          ],
          constraints: [
            { name: "world_admin_settings_id_key", constraint: "unique", columns: ["id"] }
          ]
        }, world_admin_settings_table_default),
        worldCommandLog: table({
          name: "world_command_log",
          indexes: [
            { accessor: "Id", name: "world_command_log_id_idx_btree", algorithm: "btree", columns: [
              "id"
            ] }
          ],
          constraints: [
            { name: "world_command_log_id_key", constraint: "unique", columns: ["id"] }
          ]
        }, world_command_log_table_default),
        "WorldStream.worldPlayer": table({
          name: "world_stream.world_players",
          indexes: [
            { accessor: "Identity", name: "world_players_identity_idx_btree", algorithm: "btree", columns: [
              "identity"
            ] }
          ],
          constraints: [
            { name: "world_players_identity_key", constraint: "unique", columns: ["identity"] }
          ]
        }, world_player_table_default),
        "WorldStream.worldChunk": table({
          name: "world_stream.world_chunks",
          indexes: [
            { accessor: "Scene", name: "world_chunks_scene_idx_btree", algorithm: "btree", columns: [
              "scene"
            ] }
          ],
          constraints: [
            { name: "world_chunks_scene_key", constraint: "unique", columns: ["scene"] }
          ]
        }, world_chunk_table_default),
        "WorldStream.worldEntity": table({
          name: "world_stream.world_entities",
          indexes: [
            { accessor: "EntityId", name: "world_entities_entity_id_idx_btree", algorithm: "btree", columns: [
              "entityId"
            ] }
          ],
          constraints: [
            { name: "world_entities_entity_id_key", constraint: "unique", columns: ["entityId"] }
          ]
        }, world_entity_table_default)
      });
      reducersSchema = reducers(
        reducerSchema("add_circle", add_circle_reducer_default),
        reducerSchema("add_event", add_event_reducer_default),
        reducerSchema("add_rectangle", add_rectangle_reducer_default),
        reducerSchema("admin_delete_row", admin_delete_row_reducer_default),
        reducerSchema("admin_edit_row", admin_edit_row_reducer_default),
        reducerSchema("admin_set_ability_enabled", admin_set_ability_enabled_reducer_default),
        reducerSchema("admin_set_world_rules", admin_set_world_rules_reducer_default),
        reducerSchema("admin_spawn_extra_wave", admin_spawn_extra_wave_reducer_default),
        reducerSchema("attack_monster", attack_monster_reducer_default),
        reducerSchema("bootstrap_world_stream_admin", bootstrap_world_stream_admin_reducer_default),
        reducerSchema("cast_ability", cast_ability_reducer_default),
        reducerSchema("delete_disk_shape_from_json", delete_disk_shape_from_json_reducer_default),
        reducerSchema("enter_world", enter_world_reducer_default),
        reducerSchema("initialize_admin_editor", initialize_admin_editor_reducer_default),
        reducerSchema("learn_ability", learn_ability_reducer_default),
        reducerSchema("log_mmo_events", log_mmo_events_reducer_default),
        reducerSchema("log_shapes", log_shapes_reducer_default),
        reducerSchema("log_world_commands", log_world_commands_reducer_default),
        reducerSchema("move_world_player", move_world_player_reducer_default),
        reducerSchema("open_demo_rift", open_demo_rift_reducer_default),
        reducerSchema("rift_world_stream_delete_my_entity", rift_world_stream_delete_my_entity_reducer_default),
        reducerSchema("rift_world_stream_delete_world_entity", rift_world_stream_delete_world_entity_reducer_default),
        reducerSchema("rift_world_stream_join_world", rift_world_stream_join_world_reducer_default),
        reducerSchema("rift_world_stream_leave_world", rift_world_stream_leave_world_reducer_default),
        reducerSchema("rift_world_stream_remove_chunk", rift_world_stream_remove_chunk_reducer_default),
        reducerSchema("rift_world_stream_set_chunk", rift_world_stream_set_chunk_reducer_default),
        reducerSchema("rift_world_stream_update_my_position", rift_world_stream_update_my_position_reducer_default),
        reducerSchema("rift_world_stream_upsert_my_entity", rift_world_stream_upsert_my_entity_reducer_default),
        reducerSchema("rift_world_stream_upsert_world_entity", rift_world_stream_upsert_world_entity_reducer_default),
        reducerSchema("upsert_disk_shape_from_json", upsert_disk_shape_from_json_reducer_default),
        reducerSchema("send_rift_chat", send_rift_chat_reducer_default),
        reducerSchema("world_stream.delete_my_entity", delete_my_entity_reducer_default, "WorldStream.deleteMyEntity"),
        reducerSchema("world_stream.delete_world_entity", delete_world_entity_reducer_default, "WorldStream.deleteWorldEntity"),
        reducerSchema("world_stream.join_world", join_world_reducer_default, "WorldStream.joinWorld"),
        reducerSchema("world_stream.leave_world", leave_world_reducer_default, "WorldStream.leaveWorld"),
        reducerSchema("world_stream.remove_chunk", remove_chunk_reducer_default, "WorldStream.removeChunk"),
        reducerSchema("world_stream.set_chunk", set_chunk_reducer_default, "WorldStream.setChunk"),
        reducerSchema("world_stream.update_my_position", update_my_position_reducer_default, "WorldStream.updateMyPosition"),
        reducerSchema("world_stream.upsert_my_entity", upsert_my_entity_reducer_default, "WorldStream.upsertMyEntity"),
        reducerSchema("world_stream.upsert_world_entity", upsert_world_entity_reducer_default, "WorldStream.upsertWorldEntity")
      );
      proceduresSchema = procedures();
      REMOTE_MODULE = {
        versionInfo: {
          cliVersion: "2.16.3"
        },
        tables: tablesSchema.schemaType.tables,
        reducers: reducersSchema.reducersType.reducers,
        ...proceduresSchema
      };
      tableAccessorAliases = {
        "AbilityDefinition": "abilityDefinition",
        "DiskEvent": "diskEvent",
        "DiskShape": "diskShape",
        "DiskShapeSourceLink": "diskShapeSourceLink",
        "InventoryItem": "inventoryItem",
        "MmoEventLog": "mmoEventLog",
        "Monster": "monster",
        "PlayerAbility": "playerAbility",
        "PlayerCharacter": "playerCharacter",
        "RiftChat": "riftChat",
        "RiftInstance": "riftInstance",
        "WorldAdminSettings": "worldAdminSettings",
        "WorldCommandLog": "worldCommandLog"
      };
      __qb = makeQueryBuilder(tablesSchema.schemaType);
      tables = {
        abilityDefinition: __qb.abilityDefinition,
        diskEvent: __qb.diskEvent,
        diskShape: __qb.diskShape,
        diskShapeSourceLink: __qb.diskShapeSourceLink,
        inventoryItem: __qb.inventoryItem,
        mmoEventLog: __qb.mmoEventLog,
        monster: __qb.monster,
        playerAbility: __qb.playerAbility,
        playerCharacter: __qb.playerCharacter,
        riftChat: __qb.riftChat,
        riftInstance: __qb.riftInstance,
        worldAdminSettings: __qb.worldAdminSettings,
        worldCommandLog: __qb.worldCommandLog,
        WorldStream: {
          worldPlayer: __qb["WorldStream.worldPlayer"],
          worldChunk: __qb["WorldStream.worldChunk"],
          worldEntity: __qb["WorldStream.worldEntity"]
        }
      };
      __reducerAccessors = convertToAccessorMap(reducersSchema.reducersType.reducers);
      reducers2 = {
        addCircle: __reducerAccessors.addCircle,
        addEvent: __reducerAccessors.addEvent,
        addRectangle: __reducerAccessors.addRectangle,
        adminDeleteRow: __reducerAccessors.adminDeleteRow,
        adminEditRow: __reducerAccessors.adminEditRow,
        adminSetAbilityEnabled: __reducerAccessors.adminSetAbilityEnabled,
        adminSetWorldRules: __reducerAccessors.adminSetWorldRules,
        adminSpawnExtraWave: __reducerAccessors.adminSpawnExtraWave,
        attackMonster: __reducerAccessors.attackMonster,
        bootstrapWorldStreamAdmin: __reducerAccessors.bootstrapWorldStreamAdmin,
        castAbility: __reducerAccessors.castAbility,
        deleteDiskShapeFromJson: __reducerAccessors.deleteDiskShapeFromJson,
        enterWorld: __reducerAccessors.enterWorld,
        initializeAdminEditor: __reducerAccessors.initializeAdminEditor,
        learnAbility: __reducerAccessors.learnAbility,
        logMmoEvents: __reducerAccessors.logMmoEvents,
        logShapes: __reducerAccessors.logShapes,
        logWorldCommands: __reducerAccessors.logWorldCommands,
        moveWorldPlayer: __reducerAccessors.moveWorldPlayer,
        openDemoRift: __reducerAccessors.openDemoRift,
        riftWorldStreamDeleteMyEntity: __reducerAccessors.riftWorldStreamDeleteMyEntity,
        riftWorldStreamDeleteWorldEntity: __reducerAccessors.riftWorldStreamDeleteWorldEntity,
        riftWorldStreamJoinWorld: __reducerAccessors.riftWorldStreamJoinWorld,
        riftWorldStreamLeaveWorld: __reducerAccessors.riftWorldStreamLeaveWorld,
        riftWorldStreamRemoveChunk: __reducerAccessors.riftWorldStreamRemoveChunk,
        riftWorldStreamSetChunk: __reducerAccessors.riftWorldStreamSetChunk,
        riftWorldStreamUpdateMyPosition: __reducerAccessors.riftWorldStreamUpdateMyPosition,
        riftWorldStreamUpsertMyEntity: __reducerAccessors.riftWorldStreamUpsertMyEntity,
        riftWorldStreamUpsertWorldEntity: __reducerAccessors.riftWorldStreamUpsertWorldEntity,
        upsertDiskShapeFromJson: __reducerAccessors.upsertDiskShapeFromJson,
        sendRiftChat: __reducerAccessors.sendRiftChat,
        WorldStream: {
          deleteMyEntity: __reducerAccessors["WorldStream.deleteMyEntity"],
          deleteWorldEntity: __reducerAccessors["WorldStream.deleteWorldEntity"],
          joinWorld: __reducerAccessors["WorldStream.joinWorld"],
          leaveWorld: __reducerAccessors["WorldStream.leaveWorld"],
          removeChunk: __reducerAccessors["WorldStream.removeChunk"],
          setChunk: __reducerAccessors["WorldStream.setChunk"],
          updateMyPosition: __reducerAccessors["WorldStream.updateMyPosition"],
          upsertMyEntity: __reducerAccessors["WorldStream.upsertMyEntity"],
          upsertWorldEntity: __reducerAccessors["WorldStream.upsertWorldEntity"]
        }
      };
      procedures2 = convertToAccessorMap(proceduresSchema.procedures);
      SubscriptionBuilder = class extends SubscriptionBuilderImpl {
      };
      DbConnectionBuilder2 = class extends DbConnectionBuilder {
      };
      _DbConnection = class _DbConnection extends DbConnectionImpl2 {
        constructor(config) {
          super(config);
          /** Creates a new {@link SubscriptionBuilder} to configure a subscription to the remote SpacetimeDB instance. */
          __publicField(this, "subscriptionBuilder", () => {
            return new SubscriptionBuilder(this);
          });
          this.db = __withTableAccessorAliases(this.db);
        }
      };
      /** Creates a new {@link DbConnectionBuilder} to configure and connect to the remote SpacetimeDB instance. */
      __publicField(_DbConnection, "builder", () => {
        return new DbConnectionBuilder2(REMOTE_MODULE, (config) => new _DbConnection(config));
      });
      DbConnection = _DbConnection;
    }
  });

  // ../../samples/Game3D/WorldStreamBrowserBridge/src/index.ts
  var require_index = __commonJS({
    "../../samples/Game3D/WorldStreamBrowserBridge/src/index.ts"() {
      init_WorldStreamClientBindings();
      var SERVER_URI = "wss://maincloud.spacetimedb.com";
      var DATABASE = "my-spacetime-app-xch90";
      var TOKEN_KEY = "worldstream.client.token";
      var state = {
        chunks: /* @__PURE__ */ new Map(),
        players: /* @__PURE__ */ new Map(),
        entities: /* @__PURE__ */ new Map()
      };
      var listeners = /* @__PURE__ */ new Map();
      var connection = null;
      var connectionStatus = "offline";
      var identityHex = null;
      var lastError = null;
      var subscription = null;
      function normalize(value) {
        return value.replace(/[^a-z0-9]/gi, "").toLowerCase();
      }
      function findNamedMember(root, requestedName, visited = /* @__PURE__ */ new Set(), depth = 0) {
        if (root === null || root === void 0 || typeof root !== "object" && typeof root !== "function" || depth > 7 || visited.has(root)) {
          return void 0;
        }
        visited.add(root);
        let keys = [];
        let current = root;
        let prototypeDepth = 0;
        while (current && prototypeDepth < 3) {
          try {
            keys.push(...Object.getOwnPropertyNames(current));
            current = Object.getPrototypeOf(current);
          } catch {
            break;
          }
          prototypeDepth++;
        }
        keys = Array.from(new Set(keys));
        const wanted = normalize(requestedName);
        for (const key of keys) {
          if (normalize(key) === wanted) {
            try {
              const value = root[key];
              if (value !== void 0) return value;
            } catch {
            }
          }
        }
        for (const key of keys) {
          if (key === "constructor" || key === "__proto__") continue;
          try {
            const child = root[key];
            if (child && (typeof child === "object" || typeof child === "function")) {
              const result = findNamedMember(child, requestedName, visited, depth + 1);
              if (result !== void 0) return result;
            }
          } catch {
          }
        }
        return void 0;
      }
      function notify(eventName, detail) {
        const callbacks = listeners.get(eventName);
        if (callbacks) {
          callbacks.forEach((callback) => {
            try {
              callback(detail);
            } catch (error) {
              console.error("[WorldStream] Listener error:", error);
            }
          });
        }
        if (typeof window !== "undefined") {
          window.dispatchEvent(
            new CustomEvent("worldstream:" + eventName, { detail })
          );
        }
      }
      function setStatus(status, error) {
        connectionStatus = status;
        lastError = error ? String(error) : null;
        const detail = {
          status: connectionStatus,
          identity: identityHex,
          error: lastError
        };
        console.log("[WorldStream]", detail);
        notify("status", detail);
      }
      function serializeValue(value) {
        if (typeof value === "bigint") return value.toString();
        if (value === null || value === void 0) return value;
        if (typeof value === "function") return void 0;
        if (value && typeof value.toHexString === "function") {
          return value.toHexString();
        }
        if (value instanceof Date) return value.toISOString();
        if (Array.isArray(value)) {
          return value.map(serializeValue);
        }
        if (typeof value === "object") {
          const result = {};
          Object.keys(value).forEach((key) => {
            const item = serializeValue(value[key]);
            if (item !== void 0) result[key] = item;
          });
          return result;
        }
        return value;
      }
      function rowKey(kind, row) {
        if (kind === "chunks") return String(row.scene);
        if (kind === "entities") {
          return String(row.entityId ?? row.entity_id);
        }
        const id = row.identity;
        if (id && typeof id.toHexString === "function") {
          return id.toHexString();
        }
        return String(id);
      }
      function updateCache(kind, action, row) {
        const key = rowKey(kind, row);
        const cleanRow = serializeValue(row);
        if (action === "delete") {
          state[kind].delete(key);
        } else {
          state[kind].set(key, cleanRow);
        }
        notify(kind, {
          action,
          key,
          row: cleanRow,
          rows: getRows(kind)
        });
      }
      function getRows(kind) {
        return Array.from(state[kind].values());
      }
      function snapshotTable(kind, table2) {
        if (!table2 || typeof table2.iter !== "function") return;
        try {
          state[kind].clear();
          for (const row of table2.iter()) {
            state[kind].set(rowKey(kind, row), serializeValue(row));
          }
        } catch (error) {
          console.warn("[WorldStream] Snapshot unavailable:", kind, error);
        }
      }
      function registerTableEvents(kind, table2) {
        if (!table2) {
          console.warn("[WorldStream] Table cache not found:", kind);
          return;
        }
        if (typeof table2.onInsert === "function") {
          table2.onInsert((_ctx, row) => {
            updateCache(kind, "insert", row);
          });
        }
        if (typeof table2.onUpdate === "function") {
          table2.onUpdate((_ctx, _oldRow, newRow) => {
            updateCache(kind, "update", newRow);
          });
        }
        if (typeof table2.onDelete === "function") {
          table2.onDelete((_ctx, row) => {
            updateCache(kind, "delete", row);
          });
        }
      }
      function registerSubscriptions(conn) {
        const tableNamespace = findNamedMember(tables, "worldStream") ?? findNamedMember(tables, "WorldStream") ?? tables;
        const chunkRef = findNamedMember(tableNamespace, "worldChunks");
        const playerRef = findNamedMember(tableNamespace, "worldPlayers");
        const entityRef = findNamedMember(tableNamespace, "worldEntities");
        const databaseNamespace = findNamedMember(conn.db, "worldStream") ?? findNamedMember(conn.db, "WorldStream") ?? conn.db;
        const chunkCache = findNamedMember(databaseNamespace, "worldChunks");
        const playerCache = findNamedMember(databaseNamespace, "worldPlayers");
        const entityCache = findNamedMember(databaseNamespace, "worldEntities");
        registerTableEvents("chunks", chunkCache);
        registerTableEvents("players", playerCache);
        registerTableEvents("entities", entityCache);
        const typedRefs = [chunkRef, playerRef, entityRef];
        const hasAllTypedRefs = typedRefs.every(Boolean);
        const queries = [
          "SELECT * FROM world_stream.world_chunks",
          "SELECT * FROM world_stream.world_players",
          "SELECT * FROM world_stream.world_entities"
        ];
        let builder = conn.subscriptionBuilder();
        if (typeof builder.onApplied === "function") {
          builder = builder.onApplied(() => {
            snapshotTable("chunks", chunkCache);
            snapshotTable("players", playerCache);
            snapshotTable("entities", entityCache);
            setStatus("subscribed");
            notify("ready", {
              chunks: getRows("chunks"),
              players: getRows("players"),
              entities: getRows("entities")
            });
          });
        }
        if (typeof builder.onError === "function") {
          builder = builder.onError((error) => {
            console.error("[WorldStream] Subscription error:", error);
            setStatus("subscription-error", error);
          });
        }
        subscription = builder.subscribe(
          hasAllTypedRefs ? typedRefs : queries
        );
        if (connectionStatus !== "subscribed") {
          setStatus("subscribing");
        }
      }
      function invokeReducer(name, args) {
        if (!connection) {
          throw new Error("WorldStream is not connected.");
        }
        const reducer = findNamedMember(connection.reducers, name);
        if (typeof reducer !== "function") {
          throw new Error("Generated reducer not found: " + name);
        }
        return reducer.call(connection.reducers, args);
      }
      function connect() {
        if (connection && (connectionStatus === "connecting" || connectionStatus === "connected" || connectionStatus === "subscribing" || connectionStatus === "subscribed")) {
          return connection;
        }
        setStatus("connecting");
        try {
          let builder = DbConnection.builder().withUri(SERVER_URI).withDatabaseName(DATABASE);
          try {
            const token = window.sessionStorage.getItem(TOKEN_KEY);
            if (token && typeof builder.withToken === "function") {
              builder = builder.withToken(token);
            }
          } catch {
          }
          builder = builder.onConnect((conn, identity, token) => {
            connection = conn;
            identityHex = identity?.toHexString?.() ?? String(identity);
            if (token) {
              try {
                window.sessionStorage.setItem(TOKEN_KEY, token);
              } catch {
              }
            }
            setStatus("connected");
            registerSubscriptions(conn);
          });
          if (typeof builder.onDisconnect === "function") {
            builder = builder.onDisconnect(() => {
              setStatus("disconnected");
            });
          }
          if (typeof builder.onAutomaticReconnect === "function") {
            builder = builder.onAutomaticReconnect(() => {
              setStatus("reconnecting");
            });
          }
          if (typeof builder.onConnectError === "function") {
            builder = builder.onConnectError((error) => {
              setStatus("connection-error", error);
            });
          }
          connection = builder.build();
          return connection;
        } catch (error) {
          connection = null;
          setStatus("connection-error", error);
          throw error;
        }
      }
      var api = {
        connect,
        getStatus: () => ({
          status: connectionStatus,
          identity: identityHex,
          error: lastError,
          database: DATABASE,
          server: SERVER_URI
        }),
        getChunks: () => getRows("chunks"),
        getPlayers: () => getRows("players"),
        getEntities: () => getRows("entities"),
        on(eventName, callback) {
          if (!listeners.has(eventName)) listeners.set(eventName, /* @__PURE__ */ new Set());
          listeners.get(eventName).add(callback);
          return () => listeners.get(eventName)?.delete(callback);
        },
        joinWorld(args) {
          return invokeReducer("riftWorldStreamJoinWorld", {
            displayName: String(args.displayName),
            scene: String(args.scene),
            chunkX: Number(args.chunkX),
            chunkY: Number(args.chunkY),
            x: Number(args.x),
            y: Number(args.y),
            z: Number(args.z),
            yaw: Number(args.yaw)
          });
        },
        updateMyPosition(args) {
          return invokeReducer("riftWorldStreamUpdateMyPosition", {
            scene: String(args.scene),
            chunkX: Number(args.chunkX),
            chunkY: Number(args.chunkY),
            x: Number(args.x),
            y: Number(args.y),
            z: Number(args.z),
            yaw: Number(args.yaw),
            sequence: BigInt(args.sequence ?? 1)
          });
        },
        leaveWorld() {
          return invokeReducer("riftWorldStreamLeaveWorld", {});
        },
        setChunk(args) {
          return invokeReducer("riftWorldStreamSetChunk", {
            scene: String(args.scene),
            x: Number(args.x),
            y: Number(args.y),
            width: Number(args.width),
            depth: Number(args.depth),
            assetPath: String(args.assetPath),
            enabled: Boolean(args.enabled)
          });
        },
        removeChunk(scene) {
          return invokeReducer("riftWorldStreamRemoveChunk", {
            scene: String(scene)
          });
        },
        upsertMyEntity(args) {
          return invokeReducer("riftWorldStreamUpsertMyEntity", {
            entityId: String(args.entityId),
            scene: String(args.scene),
            chunkX: Number(args.chunkX),
            chunkY: Number(args.chunkY),
            kind: String(args.kind),
            archetype: String(args.archetype),
            x: Number(args.x),
            y: Number(args.y),
            z: Number(args.z),
            yaw: Number(args.yaw),
            stateJson: String(args.stateJson ?? "{}")
          });
        },
        deleteMyEntity(entityId) {
          return invokeReducer("riftWorldStreamDeleteMyEntity", {
            entityId: String(entityId)
          });
        },
        upsertWorldEntity(args) {
          return invokeReducer("riftWorldStreamUpsertWorldEntity", {
            entityId: String(args.entityId),
            scene: String(args.scene),
            chunkX: Number(args.chunkX),
            chunkY: Number(args.chunkY),
            kind: String(args.kind),
            archetype: String(args.archetype),
            x: Number(args.x),
            y: Number(args.y),
            z: Number(args.z),
            yaw: Number(args.yaw),
            stateJson: String(args.stateJson ?? "{}")
          });
        },
        deleteWorldEntity(entityId) {
          return invokeReducer("riftWorldStreamDeleteWorldEntity", {
            entityId: String(entityId)
          });
        }
      };
      if (typeof window !== "undefined") {
        window.WorldStreamBridge = api;
        try {
          connect();
        } catch (error) {
          console.error("[WorldStream] Initial connection failed:", error);
        }
      }
    }
  });
  require_index();
})();
