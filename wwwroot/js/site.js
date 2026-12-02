(() => {
    const toggle = document.querySelector('[data-nav-toggle]');
    const menu = document.querySelector('[data-nav-menu]');
    if (toggle && menu) {
        toggle.addEventListener('click', () => {
            const expanded = toggle.getAttribute('aria-expanded') === 'true';
            toggle.setAttribute('aria-expanded', String(!expanded));
            menu.classList.toggle('is-open', !expanded);
        });
    }

    const emailInput = document.querySelector('[data-email-check]');
    const feedback = document.getElementById('emailFeedback');
    let debounce;
    if (emailInput && feedback) {
        emailInput.addEventListener('input', () => {
            clearTimeout(debounce);
            feedback.textContent = '';
            const email = emailInput.value.trim();
            if (!email || !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) return;
            debounce = setTimeout(async () => {
                try {
                    const response = await fetch(`/Account/EmailAvailable?email=${encodeURIComponent(email)}`, {
                        headers: { 'X-Requested-With': 'XMLHttpRequest' }
                    });
                    if (!response.ok) throw new Error('Request failed');
                    const data = await response.json();
                    feedback.textContent = data.message;
                    feedback.className = `field-hint ${data.available ? 'hint-success' : 'hint-error'}`;
                } catch {
                    feedback.textContent = 'Email availability could not be checked right now.';
                    feedback.className = 'field-hint hint-error';
                }
            }, 450);
        });
    }
})();

// Deliverable 4: real-time notifications (SignalR) + toasts.
window.SafeSendRealtime = (() => {
    let connection = null;
    let starting = null;
    const watched = new Map();
    const linkHandlers = [];
    const isAuthenticated = document.body?.dataset.authenticated === 'true';

    function showToast(title, message) {
        const stack = document.getElementById('toastStack');
        if (!stack) return;
        const toast = document.createElement('div');
        toast.className = 'toast';
        toast.setAttribute('role', 'status');
        const heading = document.createElement('b');
        heading.textContent = title;
        const body = document.createElement('span');
        body.textContent = message;
        toast.append(heading, body);
        stack.appendChild(toast);
        setTimeout(() => toast.classList.add('is-leaving'), 6500);
        setTimeout(() => toast.remove(), 7000);
    }

    function updateCount(count) {
        const badge = document.getElementById('notificationCount');
        if (!badge || typeof count !== 'number') return;
        badge.textContent = String(count);
        badge.hidden = count === 0;
    }

    function ensure() {
        if (!window.signalR) return Promise.reject(new Error('Real-time client could not be loaded.'));
        if (starting) return starting;
        connection = new signalR.HubConnectionBuilder()
            .withUrl('/hubs/notifications')
            .withAutomaticReconnect()
            .build();
        connection.on('notification', n => {
            showToast(n.title, n.message);
            updateCount(n.unreadCount);
            document.dispatchEvent(new CustomEvent('safesend:notification', { detail: n }));
        });
        connection.on('linkEvent', e => {
            if (!isAuthenticated) showToast(e.title, e.message); // registered users already get a "notification"
            linkHandlers.forEach(handler => handler(e));
        });
        connection.onreconnected(() => {
            watched.forEach((token, publicId) => connection.invoke('WatchLink', publicId, token).catch(() => {}));
        });
        starting = connection.start().then(() => connection).catch(error => { starting = null; throw error; });
        return starting;
    }

    async function watchLink(publicId, token) {
        watched.set(publicId, token);
        const c = await ensure();
        return c.invoke('WatchLink', publicId, token);
    }

    if (isAuthenticated) ensure().catch(() => {});
    return { ensure, watchLink, onLinkEvent: handler => linkHandlers.push(handler), showToast, updateCount };
})();
