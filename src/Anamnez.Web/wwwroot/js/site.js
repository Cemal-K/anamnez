(function () {
    'use strict';

    // 0. Site-wide Light / Dark theme toggle
    const themeToggleBtn = document.getElementById('themeToggleBtn');
    const themeToggleText = document.getElementById('themeToggleText');
    if (themeToggleBtn) {
        const syncThemeUi = function () {
            const current = document.documentElement.getAttribute('data-bs-theme') === 'dark' ? 'dark' : 'light';
            themeToggleBtn.setAttribute('aria-pressed', String(current === 'dark'));
            if (themeToggleText) {
                themeToggleText.textContent = current === 'dark' ? 'Açık Tema' : 'Koyu Tema';
            }
        };

        themeToggleBtn.addEventListener('click', function () {
            const current = document.documentElement.getAttribute('data-bs-theme') === 'dark' ? 'dark' : 'light';
            const next = current === 'dark' ? 'light' : 'dark';
            document.documentElement.setAttribute('data-bs-theme', next);
            try {
                window.localStorage.setItem('anamnez-theme', next);
            } catch {
                themeToggleBtn.setAttribute('data-theme-ephemeral', 'true');
            }
            syncThemeUi();
        });
        syncThemeUi();
    }

    // 1. Delegated confirm dialogs (CSP-safe, zero inline onsubmit)
    document.addEventListener('submit', function (event) {
        const form = event.target;
        if (!(form instanceof HTMLFormElement)) return;
        const message = form.getAttribute('data-confirm');
        if (message && !window.confirm(message)) {
            event.preventDefault();
        }
    });

    // 2. Admin Veterinarian form: filter clinic services dynamically
    const clinicSelect = document.getElementById('clinicSelect');
    const serviceOptions = document.querySelectorAll('.service-option');
    if (clinicSelect && serviceOptions.length > 0) {
        const filterClinicServices = function () {
            const cid = clinicSelect.value;
            serviceOptions.forEach(function (el) {
                const match = el.getAttribute('data-clinic-id') === cid;
                el.style.display = match ? '' : 'none';
            });
        };
        clinicSelect.addEventListener('change', filterClinicServices);
        filterClinicServices();
    }

    // 3. Appointment booking / edit: filter qualified vets + live available slots
    const bookingForm = document.querySelector('form[data-booking-form="true"]');
    if (bookingForm) {
        const serviceSelect = document.getElementById('serviceSelect');
        const vetSelect = document.getElementById('vetSelect');
        const dateInput = document.getElementById('dateInput');
        const timeInput = document.getElementById('timeInput');
        const container = document.getElementById('slotsContainer');

        let serviceVetMap = {};
        const rawMap = bookingForm.getAttribute('data-service-vet-map');
        if (rawMap) {
            try {
                serviceVetMap = JSON.parse(rawMap);
            } catch {
                serviceVetMap = {};
            }
        }

        const allVetOptions = vetSelect
            ? Array.from(vetSelect.options).map(function (opt) {
                return { value: opt.value, text: opt.text };
            })
            : [];

        const filterQualifiedVets = function () {
            if (!serviceSelect || !vetSelect || allVetOptions.length === 0) return;
            const allowedIds = serviceVetMap[serviceSelect.value];
            if (!Array.isArray(allowedIds) || allowedIds.length === 0) return;

            const currentVal = vetSelect.value;
            const allowedSet = new Set(allowedIds.map(String));
            vetSelect.replaceChildren();

            allVetOptions.forEach(function (opt) {
                if (allowedSet.has(opt.value)) {
                    const el = document.createElement('option');
                    el.value = opt.value;
                    el.textContent = opt.text;
                    vetSelect.appendChild(el);
                }
            });

            if (allowedSet.has(currentVal)) {
                vetSelect.value = currentVal;
            }
        };

        const loadSlots = async function () {
            if (!serviceSelect || !dateInput || !container) return;
            const serviceId = serviceSelect.value;
            const dateVal = dateInput.value;
            if (!serviceId || !dateVal) return;

            container.textContent = 'Müsait saatler sorgulanıyor...';
            try {
                const response = await fetch(
                    '/api/v1/appointments/available-slots?serviceId=' +
                    encodeURIComponent(serviceId) +
                    '&date=' +
                    encodeURIComponent(dateVal)
                );
                if (!response.ok) {
                    container.textContent = 'Seçilen tarih için uygun saat bilgisi alınamadı.';
                    return;
                }
                const payload = await response.json();
                const list = payload.data || [];
                container.replaceChildren();

                if (list.length === 0) {
                    container.textContent = 'Bu hizmeti veren uygun hekim bulunamadı.';
                    return;
                }

                list.forEach(function (vet) {
                    const card = document.createElement('div');
                    card.className = 'border rounded p-3 mb-2';

                    const title = document.createElement('div');
                    title.className = 'fw-semibold text-dark mb-1';
                    title.textContent = vet.title + ' ' + vet.veterinarianName;
                    card.appendChild(title);

                    const sub = document.createElement('div');
                    sub.className = 'text-secondary mb-2 tabular-nums';
                    sub.textContent = vet.clinicName + ' · ' + vet.durationMinutes + ' dk · ' + vet.price + ' TL';
                    card.appendChild(sub);

                    if (!vet.openTimes || vet.openTimes.length === 0) {
                        const empty = document.createElement('div');
                        empty.className = 'text-danger';
                        empty.textContent = 'Seçilen tarihte boş saat bulunmuyor.';
                        card.appendChild(empty);
                    } else {
                        const wrap = document.createElement('div');
                        wrap.className = 'd-flex flex-wrap gap-1';
                        vet.openTimes.forEach(function (slot) {
                            const btn = document.createElement('button');
                            btn.type = 'button';
                            btn.className = 'btn btn-outline-secondary btn-sm tabular-nums';
                            btn.textContent = slot;
                            btn.addEventListener('click', function () {
                                if (vetSelect) vetSelect.value = String(vet.veterinarianId);
                                if (timeInput) timeInput.value = slot;
                            });
                            wrap.appendChild(btn);
                        });
                        card.appendChild(wrap);
                    }

                    container.appendChild(card);
                });
            } catch {
                container.textContent = 'Saat listesi yüklenirken bağlantı kurulamadı; saati elle seçebilirsiniz.';
            }
        };

        if (serviceSelect) {
            serviceSelect.addEventListener('change', function () {
                filterQualifiedVets();
                loadSlots();
            });
        }
        if (dateInput) {
            dateInput.addEventListener('change', loadSlots);
        }
        filterQualifiedVets();
        loadSlots();
    }

    // 4. Profile page: Live MCP JSON-RPC 2.0 test console
    const mcpOutput = document.getElementById('mcpResponseOutput');
    if (mcpOutput) {
        const tokenInput = document.getElementById('mcpTokenInput');
        const petInput = document.getElementById('mcpPetNameInput');

        const sendMcp = async function (method, params) {
            const token = tokenInput ? tokenInput.value.trim() : '';
            mcpOutput.textContent = 'İstek /mcp ucuna gönderiliyor...';
            const headers = {
                'Content-Type': 'application/json',
                'Accept': 'application/json, text/event-stream'
            };
            if (token) {
                headers['Authorization'] = 'Bearer ' + token;
            }
            try {
                const resp = await fetch('/mcp', {
                    method: 'POST',
                    headers: headers,
                    body: JSON.stringify({ jsonrpc: '2.0', id: Date.now(), method: method, params: params })
                });
                const raw = await resp.text();
                let formatted = raw;
                const dataLine = raw.split(/\r?\n/).find(function (line) {
                    return line.startsWith('data: ');
                });
                if (dataLine) {
                    try {
                        const rpc = JSON.parse(dataLine.slice(6));
                        const innerText = rpc && rpc.result && rpc.result.content && rpc.result.content[0] && rpc.result.content[0].text;
                        if (innerText && (innerText.startsWith('{') || innerText.startsWith('['))) {
                            rpc.result.content[0].parsedJson = JSON.parse(innerText);
                            delete rpc.result.content[0].text;
                        }
                        formatted = JSON.stringify(rpc, null, 2);
                    } catch {
                        // intentional: plain-text MCP tool outputs fall back to raw payload
                        formatted = raw;
                    }
                }
                mcpOutput.textContent = 'HTTP ' + resp.status + ' (Streamable HTTP /mcp)\n' + formatted;
            } catch {
                mcpOutput.textContent = 'MCP sunucusuna bağlanılamadı.';
            }
        };

        document.getElementById('btnListTools')?.addEventListener('click', function () {
            sendMcp('tools/list', {});
        });
        document.getElementById('btnCallVox')?.addEventListener('click', function () {
            sendMcp('tools/call', { name: 'asi_takvimi', arguments: { hayvanAdi: (petInput && petInput.value) || 'Pamuk' } });
        });
        document.getElementById('btnCallSlots')?.addEventListener('click', function () {
            const d = new Date(Date.now() + 86400000 * 4).toISOString().slice(0, 10);
            sendMcp('tools/call', { name: 'uygun_saatler', arguments: { hizmetId: 1, tarih: d } });
        });
    }
})();
