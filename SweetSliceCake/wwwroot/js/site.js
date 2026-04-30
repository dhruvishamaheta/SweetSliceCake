document.addEventListener("DOMContentLoaded", () => {
	const animated = document.querySelectorAll(".fade-in-up");
	animated.forEach((element, index) => {
		element.style.animationDelay = `${Math.min(index * 0.08, 0.45)}s`;
	});

	const storageKey = "ssc-theme";
	const body = document.body;
	const themeToggle = document.getElementById("themeToggle");
	const moonIcon = document.getElementById("moonIcon");
	const lightIcon = document.getElementById("lightIcon");

	const setTheme = (theme) => {
		const normalized = theme === "light" ? "theme-light" : "theme-dark";
		body.classList.remove("theme-light", "theme-dark");
		body.classList.add(normalized);

		if (themeToggle) {
			themeToggle.setAttribute(
				"aria-label",
				normalized === "theme-light" ? "Switch to dark theme" : "Switch to light theme"
			);
		}

		if (moonIcon && lightIcon) {
			if (normalized === "theme-light") {
				moonIcon.style.display = "none";
				lightIcon.style.display = "block";
			} else {
				moonIcon.style.display = "block";
				lightIcon.style.display = "none";
			}
		}
	};

	const savedTheme = localStorage.getItem(storageKey);
	setTheme(savedTheme === "light" ? "light" : "dark");

	if (themeToggle) {
		themeToggle.addEventListener("click", () => {
			const useLight = !body.classList.contains("theme-light");
			themeToggle.classList.remove("is-toggling");
			requestAnimationFrame(() => themeToggle.classList.add("is-toggling"));
			setTimeout(() => themeToggle.classList.remove("is-toggling"), 380);
			setTheme(useLight ? "light" : "dark");
			localStorage.setItem(storageKey, useLight ? "light" : "dark");
		});
	}

	const wishlistBadge = document.getElementById("navWishlistCount");
	const cartBadge = document.getElementById("navCartCount");
	const wishlistIcon = document.getElementById("navWishlistIcon");

	const setBadge = (badge, value) => {
		if (!badge) return;
		const count = Number.isFinite(Number(value)) ? Number(value) : 0;
		badge.textContent = String(Math.max(0, count));
		badge.classList.toggle("show", count > 0);
	};

	const updateNavCounts = (wishlistCount, cartCount) => {
		const wishCount = Number.isFinite(Number(wishlistCount)) ? Number(wishlistCount) : 0;

		if (wishlistIcon) {
			wishlistIcon.classList.toggle("is-active", wishCount > 0);
		}

		setBadge(wishlistBadge, wishlistCount);
		setBadge(cartBadge, cartCount);
	};

	const initialWishlistCount = wishlistBadge ? Number(wishlistBadge.textContent || "0") : 0;
	const initialCartCount = cartBadge ? Number(cartBadge.textContent || "0") : 0;
	updateNavCounts(initialWishlistCount, initialCartCount);

	const toast = (message) => {
		if (!message) return;
		let node = document.getElementById("shopActionToast");
		if (!node) {
			node = document.createElement("div");
			node.id = "shopActionToast";
			node.className = "shop-action-toast";
			document.body.appendChild(node);
		}
		node.textContent = message;
		node.classList.add("show");
		setTimeout(() => node.classList.remove("show"), 1400);
	};

	const setBusy = (element, busy) => {
		if (!element) return;
		element.disabled = !!busy;
		element.classList.toggle("is-loading", !!busy);
	};

	const postAjaxForm = async (form, fallbackSubmit) => {
		const ajaxUrl = form.dataset.ajaxUrl || form.action;
		const formData = new FormData(form);

		try {
			const response = await fetch(ajaxUrl, {
				method: "POST",
				body: formData,
				headers: {
					"X-Requested-With": "XMLHttpRequest"
				}
			});

			if (!response.ok) {
				fallbackSubmit();
				return null;
			}

			const contentType = response.headers.get("content-type") || "";
			if (!contentType.includes("application/json")) {
				fallbackSubmit();
				return null;
			}

			return await response.json();
		} catch {
			fallbackSubmit();
			return null;
		}
	};

	const cartAddForms = document.querySelectorAll(".js-cart-add-form");
	cartAddForms.forEach((form) => {
		form.addEventListener("submit", async (event) => {
			event.preventDefault();
			const button = form.querySelector(".js-cart-add-btn");
			setBusy(button, true);
			const result = await postAjaxForm(form, () => form.submit());
			setBusy(button, false);
			if (!result) return;
			updateNavCounts(result.wishlistCount, result.cartCount);
			if (button) {
				const originalText = button.dataset.originalText || button.textContent || "Add to Cart";
				button.dataset.originalText = originalText;
				button.textContent = "Added";
				button.classList.add("is-added");
				setTimeout(() => {
					button.textContent = originalText;
					button.classList.remove("is-added");
				}, 900);
			}
			toast("Added to cart");
		});
	});

	const shopCustomMessageInputs = document.querySelectorAll(".shop-custom-message-input");
	shopCustomMessageInputs.forEach((textarea) => {
		const cakeId = textarea.id?.replace("shop-custom-message-", "");
		const buyNowHidden = document.querySelector(`#buy-now-custom-message-${cakeId}`);
		if (!buyNowHidden) {
			return;
		}

		const syncMessage = () => {
			buyNowHidden.value = textarea.value;
		};

		textarea.addEventListener("input", syncMessage);
		syncMessage();
	});

	const wishlistAddForms = document.querySelectorAll(".js-wishlist-add-form");
	wishlistAddForms.forEach((form) => {
		form.addEventListener("submit", async (event) => {
			event.preventDefault();
			const button = form.querySelector(".wishlist-fab");
			setBusy(button, true);
			const result = await postAjaxForm(form, () => form.submit());
			setBusy(button, false);
			if (!result) return;
			updateNavCounts(result.wishlistCount, result.cartCount);
			if (button) {
				button.classList.toggle("is-added", !!result.added);
				button.setAttribute("aria-pressed", result.added ? "true" : "false");
				button.setAttribute("data-added", result.added ? "true" : "false");
				button.setAttribute("title", result.added ? "Added to Wishlist" : "Add to Wishlist");
				button.setAttribute("aria-label", result.added ? "Added to Wishlist" : "Add to Wishlist");
			}
			toast(result.added ? "Added to wishlist" : "Removed from wishlist");
		});
	});

	const cartRemoveForms = document.querySelectorAll(".js-cart-remove-form");
	cartRemoveForms.forEach((form) => {
		form.addEventListener("submit", async (event) => {
			event.preventDefault();
			const result = await postAjaxForm(form, () => form.submit());
			if (!result) return;
			updateNavCounts(result.wishlistCount, result.cartCount);
			const row = form.closest(".cart-row");
			if (row) {
				row.remove();
			}
			toast("Removed from cart");
		});
	});

	const wishlistRemoveForms = document.querySelectorAll(".js-wishlist-remove-form");
	wishlistRemoveForms.forEach((form) => {
		form.addEventListener("submit", async (event) => {
			event.preventDefault();
			const result = await postAjaxForm(form, () => form.submit());
			if (!result) return;
			updateNavCounts(result.wishlistCount, result.cartCount);
			const card = form.closest(".wishlist-item-card")?.parentElement;
			if (card) {
				card.remove();
			}
			toast("Removed from wishlist");
		});
	});

	const qtyAdjustButtons = document.querySelectorAll(".qty-adjust-btn");
	qtyAdjustButtons.forEach((button) => {
		button.addEventListener("click", () => {
			const form = button.closest("form");
			if (!form) return;

			const input = form.querySelector(".qty-input");
			if (!input) return;

			const current = Number(input.value || "1");
			const step = Number(button.dataset.step || "0");
			const nextValue = Math.max(1, current + step);
			input.value = String(nextValue);
			form.requestSubmit();
		});
	});

	const heroSlider = document.getElementById("homeHeroSlider");
	if (heroSlider) {
		const slides = Array.from(heroSlider.querySelectorAll(".hero-slide"));
		const dots = Array.from(heroSlider.querySelectorAll(".hero-dot"));
		const prevControl = heroSlider.querySelector('[data-hero-slide="prev"]');
		const nextControl = heroSlider.querySelector('[data-hero-slide="next"]');
		const parsedInterval = Number(heroSlider.getAttribute("data-slider-interval") || "4500");
		const intervalMs = Number.isFinite(parsedInterval) && parsedInterval > 0 ? parsedInterval : 4500;

		if (slides.length > 1) {
			let activeIndex = Math.max(0, slides.findIndex((slide) => slide.classList.contains("is-active")));
			let autoplayHandle = null;

			const render = (index) => {
				activeIndex = (index + slides.length) % slides.length;
				slides.forEach((slide, idx) => {
					slide.classList.toggle("is-active", idx === activeIndex);
				});
				dots.forEach((dot, idx) => {
					dot.classList.toggle("is-active", idx === activeIndex);
				});
			};

			const next = () => render(activeIndex + 1);

			const resetAutoplay = () => {
				if (autoplayHandle) {
					window.clearInterval(autoplayHandle);
				}
				autoplayHandle = window.setInterval(next, intervalMs);
			};

			if (prevControl) {
				prevControl.addEventListener("click", () => {
					render(activeIndex - 1);
					resetAutoplay();
				});
			}

			if (nextControl) {
				nextControl.addEventListener("click", () => {
					next();
					resetAutoplay();
				});
			}

			dots.forEach((dot, idx) => {
				dot.addEventListener("click", () => {
					render(idx);
					resetAutoplay();
				});
			});

			heroSlider.addEventListener("mouseenter", () => {
				if (autoplayHandle) {
					window.clearInterval(autoplayHandle);
					autoplayHandle = null;
				}
			});

			heroSlider.addEventListener("mouseleave", resetAutoplay);

			render(activeIndex);
			resetAutoplay();
		}
	}
});
