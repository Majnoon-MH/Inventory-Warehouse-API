import { FormEvent, useCallback, useEffect, useState } from 'react';
import {
  apiRequest,
  InventoryMovementDto,
  loginWithKeycloak,
  ProductDto,
  ReconciliationReportDto,
  StockBalanceDto,
  TransferDto,
  WarehouseDto
} from './api/client';

type Tab = 'dashboard' | 'products' | 'warehouses' | 'operations' | 'transfers' | 'ledger';

export function App() {
  const [token, setToken] = useState<string>(() => sessionStorage.getItem('inv_token') ?? '');
  const [username, setUsername] = useState('admin');
  const [password, setPassword] = useState('Admin123!');
  const [tab, setTab] = useState<Tab>('dashboard');
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  const [stock, setStock] = useState<StockBalanceDto[]>([]);
  const [products, setProducts] = useState<ProductDto[]>([]);
  const [warehouses, setWarehouses] = useState<WarehouseDto[]>([]);
  const [movements, setMovements] = useState<InventoryMovementDto[]>([]);
  const [transfers, setTransfers] = useState<TransferDto[]>([]);
  const [reconciliation, setReconciliation] = useState<ReconciliationReportDto | null>(null);

  // Operation form state
  const [opType, setOpType] = useState<'stock-in' | 'stock-out' | 'adjustments'>('stock-in');
  const [opWarehouseId, setOpWarehouseId] = useState('');
  const [opProductId, setOpProductId] = useState('');
  const [opQuantity, setOpQuantity] = useState('10');
  const [opReason, setOpReason] = useState('');

  // Transfer form state
  const [trSourceId, setTrSourceId] = useState('');
  const [trDestId, setTrDestId] = useState('');
  const [trProductId, setTrProductId] = useState('');
  const [trQuantity, setTrQuantity] = useState('5');

  const loadData = useCallback(async () => {
    if (!token) return;
    setError(null);
    try {
      const [stockRes, prodRes, whRes, movRes, trRes] = await Promise.all([
        apiRequest<StockBalanceDto[]>('/api/inventory/stock', token),
        apiRequest<{ items: ProductDto[] }>('/api/products?pageSize=100', token),
        apiRequest<WarehouseDto[]>('/api/warehouses', token),
        apiRequest<{ items: InventoryMovementDto[] }>('/api/inventory/movements?pageSize=50', token),
        apiRequest<TransferDto[]>('/api/transfers', token)
      ]);
      setStock(stockRes);
      setProducts(prodRes.items);
      setWarehouses(whRes);
      setMovements(movRes.items);
      setTransfers(trRes);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load data');
    }
  }, [token]);

  useEffect(() => {
    void loadData();
  }, [loadData]);

  async function handleLogin(e: FormEvent) {
    e.preventDefault();
    setError(null);
    try {
      const accessToken = await loginWithKeycloak(username, password);
      sessionStorage.setItem('inv_token', accessToken);
      setToken(accessToken);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Login failed');
    }
  }

  function handleLogout() {
    sessionStorage.removeItem('inv_token');
    setToken('');
    setNotice(null);
    setError(null);
  }

  async function handleStockOperation(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setNotice(null);
    try {
      const qty = Number(opQuantity);
      const body =
        opType === 'adjustments'
          ? { warehouseId: opWarehouseId, productId: opProductId, quantityDelta: qty, reason: opReason }
          : { warehouseId: opWarehouseId, productId: opProductId, quantity: qty, reason: opReason || null };

      await apiRequest(`/api/inventory/${opType}`, token, { method: 'POST', body, idempotent: true });
      setNotice(`Operation '${opType}' recorded in immutable ledger.`);
      setOpReason('');
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Operation failed');
    }
  }

  async function handleCreateTransfer(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setNotice(null);
    try {
      await apiRequest('/api/transfers', token, {
        method: 'POST',
        idempotent: true,
        body: {
          sourceWarehouseId: trSourceId,
          destinationWarehouseId: trDestId,
          productId: trProductId,
          quantity: Number(trQuantity),
          notes: 'Created via dashboard'
        }
      });
      setNotice('Pending transfer created.');
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Transfer creation failed');
    }
  }

  async function handleCompleteTransfer(id: string) {
    setError(null);
    setNotice(null);
    try {
      await apiRequest(`/api/transfers/${id}/complete`, token, { method: 'POST', idempotent: true });
      setNotice('Transfer completed atomically.');
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Transfer completion failed');
    }
  }

  async function handleReconcile() {
    setError(null);
    try {
      const report = await apiRequest<ReconciliationReportDto>('/api/inventory/reconcile', token);
      setReconciliation(report);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Reconciliation failed');
    }
  }

  if (!token) {
    return (
      <main className="login-shell">
        <form className="card login-card" onSubmit={handleLogin}>
          <h1>Inventory &amp; Warehouse System</h1>
          <p className="muted">Sign in via Keycloak OIDC (`inventory` realm)</p>
          {error && <div className="alert error">{error}</div>}
          <label>
            Username
            <input value={username} onChange={(e) => setUsername(e.target.value)} required />
          </label>
          <label>
            Password
            <input type="password" value={password} onChange={(e) => setPassword(e.target.value)} required />
          </label>
          <button type="submit" className="btn primary">Sign In</button>
          <p className="muted small">Dev accounts: admin / manager-a / operator-a / viewer-a</p>
        </form>
      </main>
    );
  }

  const lowStockCount = stock.filter((s) => s.isLowStock).length;
  const totalUnits = stock.reduce((sum, s) => sum + s.onHandQuantity, 0);

  return (
    <div className="app-shell">
      <header className="topbar">
        <div>
          <strong>Inventory &amp; Warehouse Management</strong>
          <span className="badge">.NET 10 + Ledger</span>
        </div>
        <div className="topbar-actions">
          <button className="btn" onClick={() => void loadData()}>Refresh</button>
          <button className="btn" onClick={handleLogout}>Sign Out</button>
        </div>
      </header>

      <nav className="tabs">
        {(['dashboard', 'products', 'warehouses', 'operations', 'transfers', 'ledger'] as Tab[]).map((t) => (
          <button key={t} className={tab === t ? 'tab active' : 'tab'} onClick={() => setTab(t)}>
            {t.toUpperCase()}
          </button>
        ))}
      </nav>

      <main className="content">
        {error && <div className="alert error">{error}</div>}
        {notice && <div className="alert success">{notice}</div>}

        {tab === 'dashboard' && (
          <>
            <section className="stats-grid">
              <div className="card stat"><span>Active Warehouses</span><strong>{warehouses.length}</strong></div>
              <div className="card stat"><span>Tracked Products</span><strong>{products.length}</strong></div>
              <div className="card stat"><span>Total Units On-Hand</span><strong>{totalUnits}</strong></div>
              <div className="card stat warn"><span>Low-Stock Alerts</span><strong>{lowStockCount}</strong></div>
            </section>
            <section className="card">
              <h2>Current Stock Overview</h2>
              <table>
                <thead>
                  <tr><th>Warehouse</th><th>SKU</th><th>Product</th><th>On-Hand</th><th>Min Threshold</th><th>Status</th></tr>
                </thead>
                <tbody>
                  {stock.map((s) => (
                    <tr key={s.id}>
                      <td>{s.warehouseCode}</td>
                      <td><code>{s.productSku}</code></td>
                      <td>{s.productName}</td>
                      <td>{s.onHandQuantity}</td>
                      <td>{s.minimumStockThreshold}</td>
                      <td><span className={s.isLowStock ? 'pill warn' : 'pill ok'}>{s.isLowStock ? 'LOW' : 'OK'}</span></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </section>
          </>
        )}

        {tab === 'products' && (
          <section className="card">
            <h2>Products ({products.length})</h2>
            <table>
              <thead><tr><th>SKU</th><th>Name</th><th>Category</th><th>UoM</th><th>Price</th><th>Active</th></tr></thead>
              <tbody>
                {products.map((p) => (
                  <tr key={p.id}>
                    <td><code>{p.sku}</code></td><td>{p.name}</td><td>{p.categoryName}</td>
                    <td>{p.unitOfMeasure}</td><td>{p.unitPrice.toFixed(2)}</td>
                    <td>{p.isActive ? 'Yes' : 'No'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </section>
        )}

        {tab === 'warehouses' && (
          <section className="card">
            <h2>Warehouses ({warehouses.length})</h2>
            <table>
              <thead><tr><th>Code</th><th>Name</th><th>Location</th><th>Active</th></tr></thead>
              <tbody>
                {warehouses.map((w) => (
                  <tr key={w.id}>
                    <td><code>{w.code}</code></td><td>{w.name}</td><td>{w.city}, {w.country}</td><td>{w.isActive ? 'Yes' : 'No'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </section>
        )}

        {tab === 'operations' && (
          <section className="card form-card">
            <h2>Record Stock Operation (Idempotent)</h2>
            <form onSubmit={handleStockOperation} className="stack">
              <label>Operation
                <select value={opType} onChange={(e) => setOpType(e.target.value as typeof opType)}>
                  <option value="stock-in">Stock In</option>
                  <option value="stock-out">Stock Out</option>
                  <option value="adjustments">Stock Adjustment (Manager/Admin)</option>
                </select>
              </label>
              <label>Warehouse
                <select value={opWarehouseId} onChange={(e) => setOpWarehouseId(e.target.value)} required>
                  <option value="">Select warehouse...</option>
                  {warehouses.map((w) => <option key={w.id} value={w.id}>{w.code} - {w.name}</option>)}
                </select>
              </label>
              <label>Product
                <select value={opProductId} onChange={(e) => setOpProductId(e.target.value)} required>
                  <option value="">Select product...</option>
                  {products.map((p) => <option key={p.id} value={p.id}>{p.sku} - {p.name}</option>)}
                </select>
              </label>
              <label>Quantity {opType === 'adjustments' ? '(positive or negative delta)' : ''}
                <input type="number" step="0.0001" value={opQuantity} onChange={(e) => setOpQuantity(e.target.value)} required />
              </label>
              <label>Reason {opType === 'adjustments' ? '(required)' : '(optional)'}
                <input value={opReason} onChange={(e) => setOpReason(e.target.value)} required={opType === 'adjustments'} />
              </label>
              <button type="submit" className="btn primary">Submit Operation</button>
            </form>
          </section>
        )}

        {tab === 'transfers' && (
          <div className="stack">
            <section className="card form-card">
              <h2>Create Warehouse Transfer</h2>
              <form onSubmit={handleCreateTransfer} className="stack">
                <label>Source Warehouse
                  <select value={trSourceId} onChange={(e) => setTrSourceId(e.target.value)} required>
                    <option value="">Select source...</option>
                    {warehouses.map((w) => <option key={w.id} value={w.id}>{w.code} - {w.name}</option>)}
                  </select>
                </label>
                <label>Destination Warehouse
                  <select value={trDestId} onChange={(e) => setTrDestId(e.target.value)} required>
                    <option value="">Select destination...</option>
                    {warehouses.map((w) => <option key={w.id} value={w.id}>{w.code} - {w.name}</option>)}
                  </select>
                </label>
                <label>Product
                  <select value={trProductId} onChange={(e) => setTrProductId(e.target.value)} required>
                    <option value="">Select product...</option>
                    {products.map((p) => <option key={p.id} value={p.id}>{p.sku} - {p.name}</option>)}
                  </select>
                </label>
                <label>Quantity
                  <input type="number" step="0.0001" min="0.0001" value={trQuantity} onChange={(e) => setTrQuantity(e.target.value)} required />
                </label>
                <button type="submit" className="btn primary">Create Pending Transfer</button>
              </form>
            </section>
            <section className="card">
              <h2>Transfers</h2>
              <table>
                <thead><tr><th>Number</th><th>From → To</th><th>Product</th><th>Qty</th><th>Status</th><th>Action</th></tr></thead>
                <tbody>
                  {transfers.map((t) => (
                    <tr key={t.id}>
                      <td><code>{t.transferNumber}</code></td>
                      <td>{t.sourceWarehouseCode} → {t.destinationWarehouseCode}</td>
                      <td>{t.productSku}</td>
                      <td>{t.quantity}</td>
                      <td>{t.status}</td>
                      <td>
                        {t.status === 'Pending' && (
                          <button className="btn primary small-btn" onClick={() => void handleCompleteTransfer(t.id)}>
                            Complete
                          </button>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </section>
          </div>
        )}

        {tab === 'ledger' && (
          <div className="stack">
            <section className="card">
              <div className="row-between">
                <h2>Ledger Reconciliation Diagnostic</h2>
                <button className="btn primary" onClick={() => void handleReconcile()}>Run Reconciliation</button>
              </div>
              {reconciliation && (
                <p className={reconciliation.isConsistent ? 'pill ok' : 'pill warn'}>
                  Checked {reconciliation.totalPairsChecked} balances — Discrepancies: {reconciliation.discrepancyCount}
                </p>
              )}
            </section>
            <section className="card">
              <h2>Immutable Inventory Ledger</h2>
              <table>
                <thead><tr><th>Time (UTC)</th><th>WH</th><th>SKU</th><th>Type</th><th>Delta</th><th>Balance</th><th>By</th></tr></thead>
                <tbody>
                  {movements.map((m) => (
                    <tr key={m.id}>
                      <td>{new Date(m.occurredAtUtc).toLocaleString()}</td>
                      <td>{m.warehouseCode}</td>
                      <td><code>{m.productSku}</code></td>
                      <td>{m.movementType}</td>
                      <td>{m.quantityDelta > 0 ? `+${m.quantityDelta}` : m.quantityDelta}</td>
                      <td>{m.balanceAfter}</td>
                      <td>{m.performedByUserId}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </section>
          </div>
        )}
      </main>
    </div>
  );
}
