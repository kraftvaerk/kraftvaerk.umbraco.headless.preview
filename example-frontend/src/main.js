const statusElement = document.getElementById('status');
const payloadElement = document.getElementById('payload');

const params = new URLSearchParams(window.location.search);
const contentId = params.get('id');
const secret = params.get('secret');
const userId = params.get('uid');

const deliveryApiKey = import.meta.env.VITE_DELIVERY_API_KEY || 'local-preview-api-key';

function setStatus(text) {
  statusElement.textContent = text;
}

function setPayload(value) {
  payloadElement.textContent = typeof value === 'string' ? value : JSON.stringify(value, null, 2);
}

async function exchangeSecretForPreviewKey() {
  if (!secret || !userId) {
    return sessionStorage.getItem('previewKey');
  }

  const checkUrl = `/umbraco/api/custompreviewapi/check?key=${encodeURIComponent(secret)}&id=${encodeURIComponent(userId)}`;
  const response = await fetch(checkUrl);

  if (!response.ok) {
    throw new Error(`Preview key exchange failed (${response.status})`);
  }

  const previewKey = (await response.text()).replaceAll('"', '');
  sessionStorage.setItem('previewKey', previewKey);
  return previewKey;
}

async function loadPreviewContent(previewKey) {
  if (!contentId) {
    throw new Error('Missing query parameter: id');
  }

  const deliveryUrl = `/umbraco/umbraco/delivery/api/v1/content/item/${encodeURIComponent(contentId)}`;
  const response = await fetch(deliveryUrl, {
    headers: {
      'Api-Key': deliveryApiKey,
      'Preview': 'true',
      'X-UMB-PREVIEW': previewKey
    }
  });

  if (!response.ok) {
    const body = await response.text();
    throw new Error(`Preview content request failed (${response.status}): ${body}`);
  }

  return response.json();
}

async function run() {
  try {
    setStatus('Exchanging preview secret…');
    const previewKey = await exchangeSecretForPreviewKey();

    if (!previewKey) {
      throw new Error('No preview key available. Open this page from Umbraco Preview so secret and uid are provided.');
    }

    setStatus('Loading preview content from Delivery API…');
    const content = await loadPreviewContent(previewKey);
    setStatus('Preview loaded successfully.');
    setPayload(content);
  } catch (error) {
    setStatus('Preview failed.');
    setPayload(error instanceof Error ? error.message : String(error));
  }
}

run();
