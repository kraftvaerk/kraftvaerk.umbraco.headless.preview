const $ = (id) => document.getElementById(id);

const params = new URLSearchParams(window.location.search);
const contentId = params.get('id');
const secret = params.get('secret');
const userId = params.get('uid');
const culture = params.get('culture');

const deliveryApiKey = import.meta.env.VITE_DELIVERY_API_KEY || 'local-preview-api-key';

function setStatus(state, text) {
  $('status').dataset.state = state;
  $('status').textContent = text;
}

function setPayload(value) {
  $('payload').textContent = typeof value === 'string' ? value : JSON.stringify(value, null, 2);
}

// 1. Exchange the short-lived secret from the iframe URL for a preview key.
async function exchangeSecretForPreviewKey() {
  if (!secret || !userId) {
    return sessionStorage.getItem('previewKey');
  }

  const checkUrl = `/umbraco/api/custompreviewapi/check?key=${encodeURIComponent(secret)}&id=${encodeURIComponent(userId)}`;
  const response = await fetch(checkUrl);

  if (!response.ok) {
    throw new Error(`Preview key exchange failed (${response.status})`);
  }

  const previewKey = await response.json();
  sessionStorage.setItem('previewKey', previewKey);
  return previewKey;
}

// 2. Ask the Delivery API for the draft version, proving access with the preview key.
async function loadPreviewContent(previewKey) {
  if (!contentId) {
    throw new Error('Missing query parameter: id');
  }

  const headers = {
    'Api-Key': deliveryApiKey,
    'Preview': 'true',
    'X-UMB-PREVIEW': previewKey
  };
  if (culture) {
    headers['Accept-Language'] = culture;
  }

  const deliveryUrl = `/umbraco/umbraco/delivery/api/v2/content/item/${encodeURIComponent(contentId)}`;
  const response = await fetch(deliveryUrl, { headers });

  if (!response.ok) {
    const body = await response.text();
    throw new Error(`Preview content request failed (${response.status}): ${body}`);
  }

  return response.json();
}

async function run() {
  $('content-id').textContent = contentId ?? '';
  $('user-id').textContent = userId ?? '';
  $('culture').textContent = culture || '(invariant)';

  try {
    setStatus('exchanging', 'Exchanging preview secret…');
    const previewKey = await exchangeSecretForPreviewKey();

    if (!previewKey) {
      throw new Error('No preview key available. Open this page from Umbraco Preview so secret and uid are provided.');
    }
    $('preview-key-state').textContent = 'received';

    setStatus('loading', 'Loading preview content from Delivery API…');
    const content = await loadPreviewContent(previewKey);

    $('title').textContent = content.properties?.title ?? content.name;
    $('body-text').textContent = content.properties?.bodyText ?? '';
    setStatus('loaded', 'Preview loaded successfully.');
    setPayload(content);
  } catch (error) {
    setStatus('error', 'Preview failed.');
    setPayload(error instanceof Error ? error.message : String(error));
  }
}

run();
