export interface ProductDto {
  id: string;
  sku: string;
  name: string;
  categoryName: string;
  unitOfMeasure: string;
  unitPrice: number;
  minimumStockThreshold: number;
  isActive: boolean;
}

export interface WarehouseDto {
  id: string;
  code: string;
  name: string;
  city: string;
  country: string;
  isActive: boolean;
}

export interface StockBalanceDto {
  id: string;
  warehouseId: string;
  warehouseCode: string;
  warehouseName: string;
  productId: string;
  productSku: string;
  productName: string;
  onHandQuantity: number;
  minimumStockThreshold: number;
  isLowStock: boolean;
  updatedAtUtc: string;
}

export interface InventoryMovementDto {
  id: string;
  warehouseCode: string;
  productSku: string;
  productName: string;
  movementType: string;
  quantityDelta: number;
  balanceAfter: number;
  reason?: string;
  performedByUserId: string;
  occurredAtUtc: string;
}

export interface TransferDto {
  id: string;
  transferNumber: string;
  sourceWarehouseCode: string;
  destinationWarehouseCode: string;
  productSku: string;
  productName: string;
  quantity: number;
  status: string;
  createdAtUtc: string;
}

export interface ReconciliationReportDto {
  checkedAtUtc: string;
  totalPairsChecked: number;
  discrepancyCount: number;
  isConsistent: boolean;
}

const API_BASE = import.meta.env.VITE_API_BASE_URL ?? 'http://localhost:5000';
const KEYCLOAK_URL = import.meta.env.VITE_KEYCLOAK_URL ?? 'http://localhost:8080';
const KEYCLOAK_REALM = import.meta.env.VITE_KEYCLOAK_REALM ?? 'inventory';
const KEYCLOAK_CLIENT_ID = import.meta.env.VITE_KEYCLOAK_CLIENT_ID ?? 'inventory-web';

export async function loginWithKeycloak(username: string, password: string): Promise<string> {
  const tokenUrl = `${KEYCLOAK_URL}/realms/${KEYCLOAK_REALM}/protocol/openid-connect/token`;
  const body = new URLSearchParams({
    grant_type: 'password',
    client_id: KEYCLOAK_CLIENT_ID,
    username,
    password
  });

  const res = await fetch(tokenUrl, {
    method: 'POST',
    headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
    body
  });

  if (!res.ok) {
    throw new Error('Authentication failed. Verify Keycloak is running and credentials are valid.');
  }

  const data = (await res.json()) as { access_token: string };
  return data.access_token;
}

export async function apiRequest<T>(
  path: string,
  token: string,
  options: { method?: string; body?: unknown; idempotent?: boolean } = {}
): Promise<T> {
  const headers: Record<string, string> = {
    Authorization: `Bearer ${token}`,
    'Content-Type': 'application/json'
  };

  if (options.idempotent) {
    headers['Idempotency-Key'] = crypto.randomUUID();
  }

  const res = await fetch(`${API_BASE}${path}`, {
    method: options.method ?? 'GET',
    headers,
    body: options.body ? JSON.stringify(options.body) : undefined
  });

  if (!res.ok) {
    let detail = `Request failed (${res.status})`;
    try {
      const problem = (await res.json()) as { title?: string; detail?: string };
      detail = problem.detail ?? problem.title ?? detail;
    } catch {
      // keep default message
    }
    throw new Error(detail);
  }

  if (res.status === 204) return undefined as T;
  return (await res.json()) as T;
}
