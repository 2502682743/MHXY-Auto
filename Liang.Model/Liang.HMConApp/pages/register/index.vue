<template>
    <view class="login-container">
        <view class="login-wrapper">
            <view class="logo-section">
                <text class="logo-icon">📱</text>
                <text class="logo-text">用户注册</text>
            </view>

            <view class="form-section">
                <view class="input-group">
                    <text class="input-icon">📧</text>
                    <input 
                        class="login-input" 
                        placeholder="请输入邮箱" 
                        v-model="email"
                        type="email"
                        placeholder-class="input-placeholder"
                    />
                </view>

                <view class="input-group">
                    <text class="input-icon">🔑</text>
                    <input 
                        class="login-input" 
                        placeholder="请输入密码" 
                        v-model="password"
                        type="password"
                        placeholder-class="input-placeholder"
                    />
                </view>

                <view class="input-group">
                    <text class="input-icon">🔑</text>
                    <input 
                        class="login-input" 
                        placeholder="请再次输入密码" 
                        v-model="confirmPassword"
                        type="password"
                        placeholder-class="input-placeholder"
                    />
                </view>

                <view class="error-text" v-if="errorText">{{ errorText }}</view>

                <button class="login-btn" @click="handleRegister">
                    <text class="btn-text">注册</text>
                </button>

                <view class="tips">
                    <text class="tip-text" @click="goToLogin">已有账号？立即登录</text>
                </view>
            </view>
        </view>
    </view>
</template>

<script>
    import api from '../../utils/api.js';

    function md5(str) {
        const rotateLeft = (n, s) => (n << s) | (n >>> (32 - s));
        const toHex = (val) => {
            let hex = '';
            for (let i = 7; i >= 0; i--) {
                hex += ((val >> (4 * i)) & 0x0F).toString(16);
            }
            return hex;
        };
        
        const s = [
            7, 12, 17, 22, 7, 12, 17, 22, 7, 12, 17, 22, 7, 12, 17, 22,
            5, 9, 14, 20, 5, 9, 14, 20, 5, 9, 14, 20, 5, 9, 14, 20,
            4, 11, 16, 23, 4, 11, 16, 23, 4, 11, 16, 23, 4, 11, 16, 23,
            6, 10, 15, 21, 6, 10, 15, 21, 6, 10, 15, 21, 6, 10, 15, 21
        ];
        
        const K = [
            0xd76aa478, 0xe8c7b756, 0x242070db, 0xc1bdceee,
            0xf57c0faf, 0x4787c62a, 0xa8304613, 0xfd469501,
            0x698098d8, 0x8b44f7af, 0xffff5bb1, 0x895cd7be,
            0x6b901122, 0xfd987193, 0xa679438e, 0x49b40821,
            0xf61e2562, 0xc040b340, 0x265e5a51, 0xe9b6c7aa,
            0xd62f105d, 0x02441453, 0xd8a1e681, 0xe7d3fbc8,
            0x21e1cde6, 0xc33707d6, 0xf4d50d87, 0x455a14ed,
            0xa9e3e905, 0xfcefa3f8, 0x676f02d9, 0x8d2a4c8a,
            0xfffa3942, 0x8771f681, 0x6d9d6122, 0xfde5380c,
            0xa4beea44, 0x4bdecfa9, 0xf6bb4b60, 0xbebfbc70,
            0x289b7ec6, 0xeaa127fa, 0xd4ef3085, 0x04881d05,
            0xd9d4d039, 0xe6db99e5, 0x1fa27cf8, 0xc4ac5665,
            0xf4292244, 0x432aff97, 0xab9423a7, 0xfc93a039,
            0x655b59c3, 0x8f0ccc92, 0xffeff47d, 0x85845dd1,
            0x6fa87e4f, 0xfe2ce6e0, 0xa3014314, 0x4e0811a1,
            0xf7537e82, 0xbd3af235, 0x2ad7d2bb, 0xeb86d391
        ];
        
        let a0 = 0x67452301;
        let b0 = 0xefcdab89;
        let c0 = 0x98badcfe;
        let d0 = 0x10325476;
        
        str = unescape(encodeURIComponent(str));
        const bytes = [];
        for (let i = 0; i < str.length; i++) {
            bytes.push(str.charCodeAt(i));
        }
        
        const originalBitLength = bytes.length * 8;
        bytes.push(0x80);
        
        while ((bytes.length * 8) % 512 !== 448) {
            bytes.push(0x00);
        }
        
        const highBitLength = (originalBitLength >>> 32) & 0xFFFFFFFF;
        const lowBitLength = originalBitLength & 0xFFFFFFFF;
        
        bytes.push((lowBitLength >>> 24) & 0xFF);
        bytes.push((lowBitLength >>> 16) & 0xFF);
        bytes.push((lowBitLength >>> 8) & 0xFF);
        bytes.push(lowBitLength & 0xFF);
        bytes.push((highBitLength >>> 24) & 0xFF);
        bytes.push((highBitLength >>> 16) & 0xFF);
        bytes.push((highBitLength >>> 8) & 0xFF);
        bytes.push(highBitLength & 0xFF);
        
        for (let i = 0; i < bytes.length; i += 64) {
            const M = [];
            for (let j = 0; j < 16; j++) {
                M[j] = (bytes[i + j * 4] << 24) | 
                       (bytes[i + j * 4 + 1] << 16) | 
                       (bytes[i + j * 4 + 2] << 8) | 
                       bytes[i + j * 4 + 3];
            }
            
            let A = a0;
            let B = b0;
            let C = c0;
            let D = d0;
            
            for (let j = 0; j < 64; j++) {
                let F, g;
                
                if (j < 16) {
                    F = (B & C) | (~B & D);
                    g = j;
                } else if (j < 32) {
                    F = (D & B) | (~D & C);
                    g = (5 * j + 1) % 16;
                } else if (j < 48) {
                    F = B ^ C ^ D;
                    g = (3 * j + 5) % 16;
                } else {
                    F = C ^ (B | ~D);
                    g = (7 * j) % 16;
                }
                
                const dTemp = D;
                D = C;
                C = B;
                B = B + rotateLeft((A + F + K[j] + M[g]) & 0xFFFFFFFF, s[j]);
                A = dTemp;
            }
            
            a0 = (a0 + A) & 0xFFFFFFFF;
            b0 = (b0 + B) & 0xFFFFFFFF;
            c0 = (c0 + C) & 0xFFFFFFFF;
            d0 = (d0 + D) & 0xFFFFFFFF;
        }
        
        return (toHex(a0) + toHex(b0) + toHex(c0) + toHex(d0)).toLowerCase();
    }

    export default {
        data() {
            return {
                email: '',
                password: '',
                confirmPassword: '',
                errorText: ''
            };
        },
        methods: {
            async handleRegister() {
                this.errorText = '';
                
                if (!this.email) {
                    this.errorText = '请输入邮箱';
                    return;
                }

                if (!this.password) {
                    this.errorText = '请输入密码';
                    return;
                }

                if (!this.confirmPassword) {
                    this.errorText = '请确认密码';
                    return;
                }

                const emailRegex = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
                if (!emailRegex.test(this.email)) {
                    this.errorText = '请输入有效的邮箱地址';
                    return;
                }

                if (this.password.length < 6) {
                    this.errorText = '密码长度不能少于6位';
                    return;
                }

                if (this.password !== this.confirmPassword) {
                    this.errorText = '两次输入的密码不一致';
                    return;
                }

                const encryptedPassword = md5(this.password);

                uni.showLoading({ title: '注册中...' });

                try {
                    const response = await api.createUser({
                        Email: this.email,
                        Password: encryptedPassword
                    });
                    
                    uni.hideLoading();
                    uni.showToast({
                        title: '注册成功',
                        icon: 'success',
                        duration: 2000
                    });

                    setTimeout(() => {
                        uni.redirectTo({
                            url: `/pages/login/index?email=${encodeURIComponent(this.email)}`
                        });
                    }, 2000);
                } catch (err) {
                    uni.hideLoading();
                    this.errorText = err?.message || '注册失败，请稍后重试';
                }
            },
            goToLogin() {
                uni.redirectTo({
                    url: '/pages/login/index'
                });
            }
        }
    };
</script>

<style>
    .login-container {
        min-height: 100vh;
        background: linear-gradient(135deg, #1a1a2e 0%, #16213e 50%, #0f3460 100%);
        display: flex;
        align-items: center;
        justify-content: center;
        padding: 40rpx;
    }

    .login-wrapper {
        width: 100%;
        max-width: 600rpx;
        background: rgba(255, 255, 255, 0.05);
        border-radius: 32rpx;
        padding: 60rpx 40rpx;
        backdrop-filter: blur(10px);
        border: 1px solid rgba(255, 255, 255, 0.1);
    }

    .logo-section {
        text-align: center;
        margin-bottom: 60rpx;
    }

    .logo-icon {
        font-size: 100rpx;
        display: block;
        margin-bottom: 20rpx;
    }

    .logo-text {
        font-size: 48rpx;
        font-weight: bold;
        color: #fff;
    }

    .form-section {
        display: flex;
        flex-direction: column;
        gap: 30rpx;
    }

    .input-group {
        display: flex;
        align-items: center;
        background: rgba(255, 255, 255, 0.1);
        border-radius: 16rpx;
        padding: 0 24rpx;
        height: 88rpx;
    }

    .input-icon {
        font-size: 36rpx;
        margin-right: 20rpx;
    }

    .login-input {
        flex: 1;
        height: 100%;
        font-size: 32rpx;
        color: #fff;
        background: transparent;
    }

    .input-placeholder {
        color: rgba(255, 255, 255, 0.4);
    }

    .error-text {
        color: #ff4757;
        font-size: 26rpx;
        text-align: center;
        min-height: 36rpx;
    }

    .login-btn {
        background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);
        border: none;
        border-radius: 16rpx;
        height: 88rpx;
        display: flex;
        align-items: center;
        justify-content: center;
        margin-top: 20rpx;
    }

    .btn-text {
        color: #fff;
        font-size: 34rpx;
        font-weight: bold;
    }

    .tips {
        text-align: center;
        margin-top: 20rpx;
    }

    .tip-text {
        color: rgba(255, 255, 255, 0.5);
        font-size: 26rpx;
    }
</style>
