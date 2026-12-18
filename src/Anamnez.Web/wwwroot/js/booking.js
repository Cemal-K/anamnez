const booking = document.querySelector('[data-booking-form]');
if (booking) {
    const service = booking.querySelector('#serviceSelect');
    const date = booking.querySelector('#dateInput');
    const vet = booking.querySelector('#vetSelect');
    const time = booking.querySelector('#timeInput');
    const slots = document.getElementById('slotsContainer');
    let map;
    try {
        map = JSON.parse(booking.dataset.serviceVetMap);
    } catch {
        map = null;
    }
    const options = Array.from(vet.options);
    const submit = booking.querySelector('[type=submit]');
    let request;

    function filterVets() {
        const selected = vet.value;
        const ids = map?.[service.value] || [];
        const list = options.filter(o => ids.includes(Number(o.value)));
        vet.replaceChildren(new Option(!service.value ? 'Önce hizmet seçin' : list.length ? 'Hekim seçin' : 'Uygun hekim yok', ''), ...list);
        if (ids.includes(Number(selected))) vet.value = selected;
        vet.disabled = submit.disabled = !list.length;
    }

    function showVet(item) {
        const card = document.createElement('div');
        card.className = 'border rounded p-3 mb-2';
        const title = document.createElement('p');
        title.className = 'fw-semibold mb-2';
        title.textContent = `${item.title} ${item.veterinarianName} · ${item.clinicName} · ${item.durationMinutes} dk · ${item.price.toLocaleString('tr-TR')} TL`;
        card.append(title);
        if (!item.openTimes.length) card.append('Seçilen gün için boş saat yok.');
        for (const hour of item.openTimes) {
            const button = document.createElement('button');
            button.type = 'button';
            const selected = String(vet.value) === String(item.veterinarianId) && time.value === hour;
            button.className = 'btn btn-outline-secondary btn-sm m-1' + (selected ? ' active' : '');
            button.textContent = hour;
            button.onclick = () => {
                slots.querySelectorAll('button.active').forEach(b => b.classList.remove('active'));
                button.classList.add('active');
                vet.value = item.veterinarianId;
                time.value = hour;
                vet.dispatchEvent(new Event('change', { bubbles: true }));
            };
            card.append(button);
        }
        slots.append(card);
    }

    async function loadSlots() {
        request?.abort();
        if (!map) {
            slots.textContent = 'Hekim bilgileri okunamadı. Sayfayı yenileyin.';
            return;
        }
        if (!service.value || !date.value) {
            slots.textContent = 'Saatleri görmek için hizmet ve tarih seçin.';
            return;
        }
        request = new AbortController();
        slots.textContent = 'Uygun saatler aranıyor...';
        try {
            const query = new URLSearchParams({ serviceId: service.value, date: date.value });
            const response = await fetch('/api/v1/appointments/available-slots?' + query, { signal: request.signal });
            const result = await response.json();
            slots.replaceChildren();
            if (!result.data?.length) slots.textContent = result.detail || 'Seçilen gün ve hizmet için uygun hekim yok.';
            else result.data.forEach(showVet);
        } catch (error) {
            if (error.name !== 'AbortError') slots.textContent = 'Saatler yüklenemedi. Lütfen tekrar deneyin.';
        }
    }
    service.onchange = () => { filterVets(); loadSlots(); };
    date.onchange = loadSlots;
    filterVets();
    loadSlots();
}
