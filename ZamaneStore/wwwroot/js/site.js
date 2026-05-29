/* =========================================
   ZAMANÉ — main.js
   ========================================= */

/* ─── HEADER SCROLL ─────────────────────── */
const header = document.getElementById('site-header');

window.addEventListener('scroll', () => {
    header.classList.toggle('scrolled', window.scrollY > 60);
}, { passive: true });

/* ─── HERO BG LOAD ANIMATION ────────────── */
window.addEventListener('load', () => {
    const heroBg = document.querySelector('.hero-bg');
    if (heroBg) heroBg.classList.add('loaded');
});

/* ─── HAMBURGER / MOBILE MENU ───────────── */
const hamburger = document.getElementById('hamburger');
const mobileMenu = document.getElementById('mobile-menu');
const mobileLinks = document.querySelectorAll('.mobile-link');

hamburger.addEventListener('click', () => {
    const open = mobileMenu.classList.toggle('open');
    hamburger.classList.toggle('active', open);
    document.body.style.overflow = open ? 'hidden' : '';
});

mobileLinks.forEach(link => {
    link.addEventListener('click', () => {
        mobileMenu.classList.remove('open');
        hamburger.classList.remove('active');
        document.body.style.overflow = '';
    });
});

/* ─── CART STATE ────────────────────────── */
let cart = [];

function updateCartUI() {
    const countEl = document.querySelector('.cart-count');
    const itemsEl = document.getElementById('cart-items');
    const footerEl = document.getElementById('cart-footer');
    const totalEl = document.getElementById('cart-total-price');

    const total = cart.reduce((sum, item) => sum + item.price * item.qty, 0);
    countEl.textContent = cart.reduce((sum, item) => sum + item.qty, 0);

    if (cart.length === 0) {
        itemsEl.innerHTML = '<p class="cart-empty">Your cart is empty.</p>';
        footerEl.style.display = 'none';
        return;
    }

    footerEl.style.display = 'block';
    totalEl.textContent = `LE ${total.toLocaleString()}`;

    itemsEl.innerHTML = cart.map((item, idx) => `
    <div class="cart-item">
      <div class="cart-item-info">
        <p>${item.name}</p>
        <span>Qty: ${item.qty} &nbsp;|&nbsp; LE ${(item.price * item.qty).toLocaleString()}</span>
      </div>
      <button class="cart-item-remove" onclick="removeFromCart(${idx})">Remove</button>
    </div>
  `).join('');
}

function addToCart(name, price) {
    const existing = cart.find(i => i.name === name);
    if (existing) {
        existing.qty += 1;
    } else {
        cart.push({ name, price, qty: 1 });
    }
    updateCartUI();
    openCart();
}

function removeFromCart(index) {
    cart.splice(index, 1);
    updateCartUI();
}

function openCart() {
    document.getElementById('cart-sidebar').classList.add('open');
    document.getElementById('cart-overlay').classList.add('open');
    document.body.style.overflow = 'hidden';
}

function closeCart() {
    document.getElementById('cart-sidebar').classList.remove('open');
    document.getElementById('cart-overlay').classList.remove('open');
    document.body.style.overflow = '';
}

const cartBtn = document.querySelector('.cart-btn');
if (cartBtn) cartBtn.addEventListener('click', openCart);

// Expose to inline handlers
window.addToCart = addToCart;
window.removeFromCart = removeFromCart;
window.closeCart = closeCart;

/* ─── PRODUCTS GRID SCROLL ──────────────── */
const grid = document.getElementById('bestsellers-grid');
const bsPrev = document.getElementById('bs-prev');
const bsNext = document.getElementById('bs-next');

if (grid && bsPrev && bsNext) {
    function getScrollAmount() {
        const card = grid.querySelector('.product-card');
        if (!card) return 300;
        return card.offsetWidth + 16;
    }

    bsNext.addEventListener('click', () => {
        grid.scrollBy({ left: getScrollAmount(), behavior: 'smooth' });
    });
    bsPrev.addEventListener('click', () => {
        grid.scrollBy({ left: -getScrollAmount(), behavior: 'smooth' });
    });
}

/* ─── EMAIL SUBSCRIBE ───────────────────── */
const joinForm = document.getElementById('join-form');
if (joinForm) {
    joinForm.addEventListener('submit', function (e) {
        e.preventDefault();
        const input = document.getElementById('join-email');
        const feedback = document.getElementById('join-feedback');
        const email = input.value.trim();

        fetch('/Subscribe', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ email: email })
        })
            .then(function (r) {
                if (r.ok) {
                    const name = email.split('\u0040')[0];
                    feedback.style.color = '';
                    feedback.textContent = '\u2713 You\'re on the list, ' + name + '!';
                    input.value = '';
                } else if (r.status === 409) {
                    feedback.style.color = '#1a1510';
                    feedback.textContent = 'You\'re already subscribed!';
                } else {
                    feedback.style.color = '#1a1510';
                    feedback.textContent = 'Something went wrong. Please try again.';
                }
                setTimeout(function () {
                    feedback.textContent = '';
                    feedback.style.color = '';
                }, 4000);
            })
            .catch(function () {
                feedback.style.color = '#1a1510';
                feedback.textContent = 'Something went wrong. Please try again.';
            });
    });
}

/* ─── GSAP SCROLL ANIMATIONS ──────────────
   Wrapped in DOMContentLoaded to guarantee
   all elements exist before GSAP queries them
   ─────────────────────────────────────────── */
document.addEventListener('DOMContentLoaded', () => {

    // Guard: if GSAP didn't load for any reason, bail out silently
    if (typeof gsap === 'undefined') return;

    gsap.registerPlugin(ScrollTrigger);

    // 1. Section titles — slide in from above
    gsap.utils.toArray('.section-title').forEach(title => {
        gsap.from(title, {
            scrollTrigger: {
                trigger: title,
                start: 'top 90%',
                toggleActions: 'play none none reverse'
            },
            opacity: 0,
            y: -50,
            duration: 1,
            ease: 'power3.out'
        });
    });

    // 2. Product cards — staggered 3D rise
    gsap.from('.product-card', {
        scrollTrigger: {
            trigger: '.best-sellers',
            start: 'top 70%'
        },
        opacity: 0,
        y: 100,
        rotationX: -15,
        scale: 0.9,
        duration: 1.2,
        stagger: 0.2,
        ease: 'expo.out'
    });

    // 3. Collection cards — slide in from right
    gsap.from('.collection-card', {
        scrollTrigger: {
            trigger: '.collections-section',
            start: 'top 80%'
        },
        opacity: 0,
        x: 50,
        duration: 1,
        stagger: 0.15,
        ease: 'back.out(1.7)'
    });

    // 4. Hero parallax
    const heroImg = document.querySelector('.hero-img');
    if (heroImg) {
        gsap.to(heroImg, {
            scrollTrigger: {
                trigger: '.hero',
                start: 'top top',
                end: 'bottom top',
                scrub: true
            },
            y: 150,
            scale: 1.2
        });
    }

    // 5. Join section — elastic scale-in
    const joinInner = document.querySelector('.join-inner');
    if (joinInner) {
        gsap.from(joinInner, {
            scrollTrigger: {
                trigger: '.join-section',
                start: 'top 85%'
            },
            opacity: 0,
            scale: 0.5,
            duration: 1,
            ease: 'elastic.out(1, 0.5)'
        });
    }
});