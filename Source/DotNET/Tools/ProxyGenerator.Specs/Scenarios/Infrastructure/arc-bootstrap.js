// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

// Arc Module Loader - Loads built JavaScript files from dist/cjs
(function() {
    // Check if we've already been loaded
    if (globalThis.__arcBootstrapLoaded) {
        if (globalThis.__write_to_file) {
            globalThis.__write_to_file('[ArcBootstrap] ALREADY LOADED - skipping re-initialization');
        }
        return;
    }
    globalThis.__arcBootstrapLoaded = true;
    
    if (globalThis.__write_to_file) {
        globalThis.__write_to_file('[ArcBootstrap] LOADING for the first time');
    }

    // Console shim for environments where console is not natively available (e.g., ClearScript V8).
    // Without this, bare console.log/error calls inside the module loader throw ReferenceError,
    // which causes @cratis/fundamentals to be only partially cached — leaving exports like `field`
    // missing, which in turn causes "TypeError: (0, fundamentals_1.field) is not a function".
    if (!globalThis.console) {
        globalThis.console = {
            log: function() {},
            warn: function() {},
            error: function() {},
            info: function() {},
            debug: function() {}
        };
    }

    // Node.js process shim (required by some modules)
    if (!globalThis.process) {
        globalThis.process = {
            env: {},
            platform: 'darwin',
            version: 'v20.0.0',
            versions: { node: '20.0.0' },
            cwd: function() { return '/'; },
            nextTick: function(fn) { setTimeout(fn, 0); },
            stderr: { write: function() {} },
            stdout: { write: function() {} }
        };
    }

    // URL API shim (required by some modules)
    if (!globalThis.URL) {
        globalThis.URL = class URL {
            constructor(url, base) {
                // Simple URL combination logic
                if (base && !url.startsWith('http')) {
                    // Remove trailing slash from base
                    const cleanBase = base.endsWith('/') ? base.slice(0, -1) : base;
                    // Add leading slash to url if missing
                    const cleanUrl = url.startsWith('/') ? url : '/' + url;
                    this.href = cleanBase + cleanUrl;
                } else {
                    this.href = url;
                }
                
                // Parse the URL
                const urlObj = this.href.match(/^(https?):\/\/([^/:]+)(:(\d+))?(\/.*)?$/);
                if (urlObj) {
                    this.protocol = urlObj[1] + ':';
                    this.hostname = urlObj[2];
                    this.port = urlObj[4] || '';
                    this.host = this.port ? `${this.hostname}:${this.port}` : this.hostname;
                    this.pathname = urlObj[5] || '/';
                    this.search = '';
                    this.hash = '';
                } else {
                    // Fallback for malformed URLs
                    this.protocol = '';
                    this.host = '';
                    this.hostname = '';
                    this.port = '';
                    this.pathname = this.href;
                    this.search = '';
                    this.hash = '';
                }
            }
            toString() {
                return this.href;
            }
        };
    }

    // Headers API shim (required by the RFC QUERY method request builder)
    if (!globalThis.Headers) {
        globalThis.Headers = class Headers {
            constructor(init) {
                this._values = {};
                if (!init) return;
                const entries = typeof init.forEach === 'function' && !Array.isArray(init)
                    ? (() => { const collected = []; init.forEach((value, name) => collected.push([name, value])); return collected; })()
                    : Array.isArray(init) ? init : Object.entries(init);
                for (const [name, value] of entries) this.set(name, value);
            }
            has(name) { return Object.prototype.hasOwnProperty.call(this._values, String(name).toLowerCase()); }
            get(name) { return this.has(name) ? this._values[String(name).toLowerCase()] : null; }
            set(name, value) { this._values[String(name).toLowerCase()] = String(value); }
            append(name, value) { const existing = this.get(name); this.set(name, existing === null ? value : `${existing}, ${value}`); }
            delete(name) { delete this._values[String(name).toLowerCase()]; }
            forEach(callback) { for (const [name, value] of Object.entries(this._values)) callback(value, name, this); }
            entries() { return Object.entries(this._values)[Symbol.iterator](); }
        };
    }

    // AbortController API shim (required by fetch for cancellation)
    if (!globalThis.AbortController) {
        globalThis.AbortController = class AbortController {
            constructor() {
                this.signal = {
                    aborted: false,
                    addEventListener: function() {},
                    removeEventListener: function() {}
                };
            }
            abort() {
                this.signal.aborted = true;
            }
        };
    }

    // Event and EventTarget API shims (required by command execution state)
    if (!globalThis.Event) {
        globalThis.Event = class Event {
            constructor(type) {
                this.type = String(type);
            }
        };
    }

    if (!globalThis.EventTarget) {
        globalThis.EventTarget = class EventTarget {
            constructor() {
                this._listeners = {};
            }
            addEventListener(type, listener) {
                if (!listener) return;
                const listeners = this._listeners[type] ?? (this._listeners[type] = []);
                if (!listeners.includes(listener)) listeners.push(listener);
            }
            removeEventListener(type, listener) {
                const listeners = this._listeners[type];
                if (!listeners) return;
                const index = listeners.indexOf(listener);
                if (index >= 0) listeners.splice(index, 1);
            }
            dispatchEvent(event) {
                for (const listener of [...(this._listeners[event.type] ?? [])]) {
                    if (typeof listener === 'function') listener.call(this, event);
                    else listener.handleEvent(event);
                }
                return true;
            }
        };
    }

    // URLSearchParams API shim (required for query string manipulation)
    if (!globalThis.URLSearchParams) {
        globalThis.URLSearchParams = class URLSearchParams {
            constructor(init) {
                this._params = {};
                if (typeof init === 'string') {
                    // Parse query string
                    if (init.startsWith('?')) init = init.slice(1);
                    init.split('&').forEach(pair => {
                        const [key, value] = pair.split('=');
                        if (!key) {
                            return;
                        }

                        const decodedKey = decodeURIComponent(key);
                        const decodedValue = decodeURIComponent(value || '');
                        this.append(decodedKey, decodedValue);
                    });
                } else if (init) {
                    // Copy from object or another URLSearchParams
                    for (const key in init) {
                        const value = init[key];
                        if (Array.isArray(value)) {
                            value.forEach(item => this.append(key, item));
                        } else {
                            this.set(key, value);
                        }
                    }
                }
            }
            append(name, value) {
                if (!Object.prototype.hasOwnProperty.call(this._params, name)) {
                    this._params[name] = [];
                }

                this._params[name].push(String(value));
            }
            set(name, value) {
                this._params[name] = [String(value)];
            }
            get(name) {
                if (!Object.prototype.hasOwnProperty.call(this._params, name)) {
                    return null;
                }

                const values = this._params[name];
                return values.length > 0 ? values[0] : null;
            }
            getAll(name) {
                if (!Object.prototype.hasOwnProperty.call(this._params, name)) {
                    return [];
                }

                return this._params[name].slice();
            }
            has(name) {
                return name in this._params;
            }
            delete(name) {
                delete this._params[name];
            }
            toString() {
                const entries = [];

                Object.keys(this._params).forEach(key => {
                    const values = this._params[key];
                    values.forEach(value => {
                        entries.push(`${encodeURIComponent(key)}=${encodeURIComponent(value)}`);
                    });
                });

                return entries.join('&');
            }
        };
    }

    // Timer API shims (required by WebSocket and other modules)
    const timers = {};
    let nextTimerId = 1;
    
    if (!globalThis.setTimeout) {
        globalThis.setTimeout = function(callback, delay, ...args) {
            const timerId = nextTimerId++;
            timers[timerId] = {
                callback: callback,
                args: args,
                type: 'timeout'
            };
            // Since we can't actually schedule it, execute immediately
            // This is a limitation of the test environment, but it won't block
            try {
                callback(...args);
            } catch (e) {
                console.error('setTimeout callback error:', e);
            }
            return timerId;
        };
    }
    
    if (!globalThis.setInterval) {
        globalThis.setInterval = function(callback, delay, ...args) {
            const timerId = nextTimerId++;
            timers[timerId] = {
                callback: callback,
                args: args,
                type: 'interval'
            };
            // We can't truly schedule intervals in V8, so we just store the reference
            // The actual interval behavior won't work, but it won't crash
            return timerId;
        };
    }
    
    if (!globalThis.clearTimeout) {
        globalThis.clearTimeout = function(timerId) {
            delete timers[timerId];
        };
    }
    
    if (!globalThis.clearInterval) {
        globalThis.clearInterval = function(timerId) {
            delete timers[timerId];
        };
    }

    // Module cache and loading state tracking
    const moduleCache = {};
    const loadingModules = new Set(); // Track modules currently being loaded to prevent circular loops
    
    // Map of module specifiers to built JavaScript file paths (dist/cjs)
    const modulePathMap = {
        '@cratis/fundamentals': 'node_modules/@cratis/fundamentals/dist/cjs/index.js',
        '@cratis/fundamentals/reflection': 'node_modules/@cratis/fundamentals/dist/cjs/reflection.js',
        'rxjs': 'node_modules/rxjs/dist/cjs/index.js',
        '@cratis/arc/commands': 'Arc/dist/cjs/commands/index.js',
        '@cratis/arc/identity': 'Arc/dist/cjs/identity/index.js',
        '@cratis/arc/localization': 'Arc/dist/cjs/localization/index.js',
        '@cratis/arc/messaging': 'Arc/dist/cjs/messaging/index.js',
        '@cratis/arc/queries': 'Arc/dist/cjs/queries/index.js',
        '@cratis/arc/reflection': 'Arc/dist/cjs/reflection/index.js',
        '@cratis/arc/validation': 'Arc/dist/cjs/validation/index.js',
        '@cratis/arc': 'Arc/dist/cjs/index.js',
        '@cratis/arc.react/commands': 'Arc.React/dist/cjs/commands/index.js',
        '@cratis/arc.react/dialogs': 'Arc.React/dist/cjs/dialogs/index.js',
        '@cratis/arc.react/identity': 'Arc.React/dist/cjs/identity/index.js',
        '@cratis/arc.react/messaging': 'Arc.React/dist/cjs/messaging/index.js',
        '@cratis/arc.react/queries': 'Arc.React/dist/cjs/queries/index.js',
        '@cratis/arc.react': 'Arc.React/dist/cjs/index.js'
    };

    // Resolve module specifier to file path
    function resolveModulePath(specifier, fromPath) {
        // Special handling for React and JSX runtime - these are polyfills, not real modules
        if (specifier === 'react' || specifier === 'react/jsx-runtime') {
            return '__POLYFILL__' + specifier;
        }

        // RxJS is consumed as an external dependency by the built Arc packages and needs to
        // resolve directly from node_modules in the ClearScript test host.
        if (specifier === 'rxjs') {
            return 'node_modules/rxjs/dist/cjs/index.js';
        }
        if (specifier.startsWith('rxjs/')) {
            const subPath = specifier.substring('rxjs/'.length);
            const candidates = [
                `node_modules/rxjs/dist/cjs/${subPath}.js`,
                `node_modules/rxjs/dist/cjs/${subPath}/index.js`,
                `node_modules/rxjs/${subPath}.js`,
                `node_modules/rxjs/${subPath}/index.js`
            ];
            for (const candidate of candidates) {
                if (__fileExists(candidate)) {
                    return candidate;
                }
            }
        }
        
        // Direct mapping for package imports
        if (modulePathMap[specifier]) {
            return modulePathMap[specifier];
        }
        
        // Relative imports (e.g., './ObservableQueryConnection', './commands')
        if (specifier.startsWith('./') || specifier.startsWith('../')) {
            if (!fromPath) {
                throw new Error(`Cannot resolve relative import '${specifier}' without context`);
            }
            
            // Get directory of the current module
            const fromDir = fromPath.substring(0, fromPath.lastIndexOf('/'));
            
            // Resolve relative path
            let resolved = fromDir + '/' + specifier;
            
            // Normalize path (remove './' and '../')
            const parts = resolved.split('/');
            const normalized = [];
            for (let i = 0; i < parts.length; i++) {
                if (parts[i] === '.' || parts[i] === '') continue;
                if (parts[i] === '..') {
                    normalized.pop();
                } else {
                    normalized.push(parts[i]);
                }
            }
            resolved = normalized.join('/');
            
            // Add .js extension if not present
            if (!resolved.endsWith('.js')) {
                // Check if it's a directory import (like './commands')
                const indexPath = resolved + '/index.js';
                if (__fileExists(indexPath)) {
                    return indexPath;
                }
                // Otherwise it's a file import
                resolved += '.js';
            }
            
            return resolved;
        }
        
        throw new Error(`Unknown module: ${specifier}`);
    }

    // Load a JavaScript module
    function loadModule(modulePath, fromPath) {
        // Handle polyfill markers
        if (modulePath && modulePath.startsWith('__POLYFILL__')) {
            const specifier = modulePath.substring('__POLYFILL__'.length);
            if (specifier === 'react') {
                return getReactShim();
            }
            if (specifier === 'react/jsx-runtime') {
                return {
                    jsx: function(type, props) {
                        return { type: type, props: props || {} };
                    },
                    jsxs: function(type, props) {
                        return { type: type, props: props || {} };
                    },
                    Fragment: 'Fragment'
                };
            }
        }
        
        // Check cache first
        if (moduleCache[modulePath]) {
            if (globalThis.__write_to_file && modulePath.includes('fundamentals')) {
                globalThis.__write_to_file('[ModuleCache] HIT for: ' + modulePath);
            }
            return moduleCache[modulePath].exports;
        }

        if (globalThis.__write_to_file && modulePath.includes('fundamentals')) {
            globalThis.__write_to_file('[ModuleCache] MISS for: ' + modulePath);
        }

        // Check if we're already loading this module (circular dependency)
        if (loadingModules.has(modulePath)) {
            // Return a placeholder that will be filled in when the module finishes loading
            // Create an empty exports object that will be populated
            if (!moduleCache[modulePath]) {
                moduleCache[modulePath] = { exports: {} };
            }
            return moduleCache[modulePath].exports;
        }

        // Mark this module as being loaded
        loadingModules.add(modulePath);

        try {
            // Read JavaScript source from filesystem
            let jsCode;
            try {
                jsCode = __readJavaScriptFile(modulePath);
            } catch (error) {
                throw new Error(`Failed to read module '${modulePath}': ${error.message}`);
            }

            // Create module context
            const module = { exports: {} };
            const exports = module.exports;
            
            // Cache the module immediately (before execution) to handle circular dependencies
            moduleCache[modulePath] = module;
            
            // Create a require function for this module
            const moduleRequire = function(specifier) {
                // Handle built-in polyfills
                if (specifier === 'react') {
                    return getReactShim();
                }
                if (specifier === 'react/jsx-runtime') {
                    return {
                        jsx: function(type, props) {
                            return { type: type, props: props || {} };
                        },
                        jsxs: function(type, props) {
                            return { type: type, props: props || {} };
                        },
                        Fragment: 'Fragment'
                    };
                }
                
                const resolvedPath = resolveModulePath(specifier, modulePath);
                return loadModule(resolvedPath, modulePath);
            };
            
            // Wrap in function to provide CommonJS module scope
            const moduleFunction = new Function('require', 'module', 'exports', '__dirname', '__filename', jsCode);
            
            // Execute module
            const dirname = modulePath.substring(0, modulePath.lastIndexOf('/'));
            moduleFunction(moduleRequire, module, exports, dirname, modulePath);
            
            // Export important classes from @cratis/fundamentals to globalThis
            // so they're available everywhere (especially for Fields metadata access)
            if (modulePath.includes('fundamentals')) {
                // Add TimeSpan class for testing (not in actual @cratis/fundamentals package)
                if (!module.exports.TimeSpan) {
                    module.exports.TimeSpan = class TimeSpan {
                        constructor(value) {
                            console.log(`[TimeSpan] Constructor called with value:`, value, `type:`, typeof value);
                            if (typeof value === 'string') {
                                this.value = value;
                            } else if (value && typeof value === 'object' && value.value) {
                                this.value = value.value;  // Handle {value: "00:30:00"} from deserialization
                            } else {
                                this.value = '00:00:00';
                            }
                            console.log(`[TimeSpan] Final value:`, this.value);
                        }
                        toString() { return this.value; }
                        toJSON() {
                            console.log(`[TimeSpan] toJSON called, returning:`, this.value);
                            return this.value;
                        }
                        static parse(value) { return new TimeSpan(value); }
                    };
                    console.log('[Module] Injected TimeSpan into @cratis/fundamentals');
                }

                // Export TimeSpan to globalThis for easy access
                if (module.exports.TimeSpan) {
                    if (!globalThis.TimeSpan) {
                        globalThis.TimeSpan = module.exports.TimeSpan;
                        console.log('[Module] Exported TimeSpan to globalThis');
                    } else {
                        module.exports.TimeSpan = globalThis.TimeSpan;
                        console.log('[Module] Using existing globalThis.TimeSpan');
                    }
                }
                
                if (module.exports.Fields) {
                    if (!globalThis.Fields) {
                        globalThis.Fields = module.exports.Fields;
                        console.log('[Module] Exported Fields to globalThis');
                    } else {
                        // Replace module exports with globalThis version to ensure singleton
                        module.exports.Fields = globalThis.Fields;
                        console.log('[Module] Using existing globalThis.Fields');
                    }
                }
                if (module.exports.JsonSerializer) {
                    if (!globalThis.JsonSerializer) {
                        globalThis.JsonSerializer = module.exports.JsonSerializer;
                        console.log('[Module] Exported JsonSerializer to globalThis');
                    } else {
                        // Replace module exports with globalThis version to ensure singleton
                        module.exports.JsonSerializer = globalThis.JsonSerializer;
                        console.log('[Module] Using existing globalThis.JsonSerializer');
                    }
                }
                // Update the cache to reflect the singleton exports
                moduleCache[modulePath] = module;
            }
            
            return module.exports;
        } finally {
            // Remove from loading set after execution completes
            loadingModules.delete(modulePath);
        }
    }

    // Minimal React shim for type compatibility
    function getReactShim() {
        return {
            createElement: function() { return {}; },
            Component: class Component {},
            useState: function() { return [null, function() {}]; },
            useEffect: function() {},
            useMemo: function(fn) { return fn(); },
            useCallback: function(fn) { return fn; },
            useContext: function() { return {}; },
            createContext: function() { return {}; }
        };
    }

    // Global require function
    globalThis.require = function(specifier) {
        try {
            // Handle built-in polyfills
            if (specifier === 'react') {
                return getReactShim();
            }
            
            // Handle react/jsx-runtime - used by JSX transpiled code
            if (specifier === 'react/jsx-runtime') {
                return {
                    jsx: function(type, props) {
                        return { type: type, props: props || {} };
                    },
                    jsxs: function(type, props) {
                        return { type: type, props: props || {} };
                    },
                    Fragment: 'Fragment'
                };
            }
            
            // Handle relative imports (DTO classes) - these don't have a fromPath context
            // Instead of creating empty stubs, return the class from globalThis where it was
            // exported by the module wrapper (with all its decorator metadata intact!)
            if (specifier.startsWith('./') || specifier.startsWith('../')) {
                // Extract the class name from the path
                const className = specifier.split('/').pop().replace(/\.js$/, '');
                
                // Cache key for relative imports - use just the class name since they're in globalThis
                const cacheKey = '__relative__' + className;
                
                console.log('[GlobalRequire] Relative import: ' + specifier + ', className: ' + className);
                console.log('[GlobalRequire] globalThis[' + className + '] exists: ' + (globalThis[className] !== undefined));
                
                // Debug: List all available classes in globalThis that might match
                if (!globalThis[className]) {
                    var available = [];
                    for (var key in globalThis) {
                        if (key.indexOf(className) >= 0 || className.indexOf(key) >= 0) {
                            available.push(key);
                        }
                    }
                    if (available.length > 0) {
                        console.log('[GlobalRequire] Similar names in globalThis: ' + available.join(', '));
                    }
                }
                
                // Check cache first to ensure we always return the same wrapper object
                if (moduleCache[cacheKey]) {
                    console.log('[GlobalRequire] Returning cached module for: ' + className);
                    return moduleCache[cacheKey].exports;
                }
                
                // Return the class from globalThis if it exists, otherwise return empty stub
                if (globalThis[className]) {
                    const result = {
                        [className]: globalThis[className]
                    };
                    console.log('[GlobalRequire] Returning: ' + JSON.stringify(Object.keys(result)));
                    // Only check Fields if it exists
                    if (typeof Fields !== 'undefined' && Fields && Fields.getFieldsForType) {
                        console.log('[GlobalRequire] Class has Fields metadata: ' + Fields.getFieldsForType(globalThis[className]).length);
                    }
                    
                    // Cache the module for future requires
                    moduleCache[cacheKey] = { exports: result };
                    
                    return result;
                }
                // Fallback to empty constructor if class not found in globalThis
                console.log('[GlobalRequire] WARNING: Returning empty stub for ' + className);
                const emptyResult = {
                    [className]: class {}
                };
                moduleCache[cacheKey] = { exports: emptyResult };
                return emptyResult;
            }
            
            const modulePath = resolveModulePath(specifier);
            return loadModule(modulePath);
        } catch (error) {
            console.error(`Error loading module '${specifier}':`, error.message);
            throw error;
        }
    };

    // Mock fetch for testing
    globalThis.fetch = function(url, options) {
        return new Promise(function(resolve, reject) {
            if (globalThis.__fetchHandler) {
                globalThis.__fetchHandler(url, options, resolve, reject);
            } else {
                reject(new Error('No fetch handler configured'));
            }
        });
    };

    // Export for debugging
    globalThis.__moduleRegistry = {
        cache: moduleCache,
        loadingModules: loadingModules,
        require: globalThis.require
    };

    // Pre-load @cratis/fundamentals so the fully-populated module (including the `field`
    // decorator export) is in the module cache before any generated TypeScript type code runs.
    // TypeScript 6 emits separate require() calls for each import statement from the same
    // module. The second call must hit a fully-populated cache entry — not a partial one that
    // was interrupted by a missing console or other environment issue during the first load.
    try {
        loadModule('node_modules/@cratis/fundamentals/dist/cjs/index.js');
    } catch (e) {
        if (globalThis.__write_to_file) {
            globalThis.__write_to_file('[ArcBootstrap] Failed to pre-load @cratis/fundamentals: ' + (e && e.message));
        }
    }
})();
