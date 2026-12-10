// Backend-এর সাথে যোগাযোগের একমাত্র জায়গা। সব error বাংলা বার্তাসহ ApiError হয়ে আসে।
const BASE_URL = (import.meta.env.VITE_API_URL || 'http://localhost:8080').replace(/\/+$/, '');

export class ApiError extends Error {
  constructor(message, { status = 0, code = 'UNKNOWN' } = {}) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.code = code;
  }
}

async function request(method, path, { body, headers, signal } = {}) {
  let res;
  try {
    res = await fetch(BASE_URL + path, {
      method,
      headers: {
        ...(body !== undefined ? { 'Content-Type': 'application/json' } : {}),
        ...headers,
      },
      body: body !== undefined ? JSON.stringify(body) : undefined,
      signal,
    });
  } catch (e) {
    // ইচ্ছা করে বাতিল করা request (যেমন নতুন search শুরু হওয়ায়) সার্ভার-সমস্যা নয়; ডাকা জায়গা নিজে চিনে নেয়
    if (e?.name === 'AbortError') throw e;
    throw new ApiError('সার্ভারের সাথে যোগাযোগ করা যাচ্ছে না। ইন্টারনেট বা সার্ভার চালু আছে কিনা দেখে আবার চেষ্টা করুন।', {
      code: 'NETWORK',
    });
  }

  const text = await res.text();
  let data = null;
  if (text) {
    try {
      data = JSON.parse(text);
    } catch {
      data = null;
    }
  }

  if (!res.ok) {
    const message =
      data && typeof data.message === 'string' && data.message
        ? data.message
        : 'কিছু একটা সমস্যা হয়েছে। আবার চেষ্টা করুন।';
    throw new ApiError(message, { status: res.status, code: (data && data.code) || 'UNKNOWN' });
  }
  return data;
}

export const api = {
  get: (path, { signal } = {}) => request('GET', path, { signal }),
  post: (path, body, headers) => request('POST', path, { body: body ?? {}, headers }),
  patch: (path, body) => request('PATCH', path, { body: body ?? {} }),
};

export const API_BASE_URL = BASE_URL;
