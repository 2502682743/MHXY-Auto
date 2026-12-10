<template>
    <view class="container">
        <view class="header">
            <view class="header-top">
                <text class="title">主控端</text>
                <view class="status-bar">
                    <view :class="['status-dot', isOnline ? 'connected' : 'disconnected']"></view>
                    <text class="status-text">{{ isOnline ? '在线' : '离线' }}</text>
                </view>
            </view>
            <view class="header-bottom">
                <view :class="['device-count', { active: filterType === 'online' }]" @click="setFilter('online')">
                    <text class="count-num">{{ onlineCount }}</text>
                    <text class="count-label">在线设备</text>
                </view>
                <view :class="['device-count', { active: filterType === 'offline' }]" @click="setFilter('offline')">
                    <text class="count-num">{{ offlineCount }}</text>
                    <text class="count-label">离线设备</text>
                </view>
                <view :class="['device-count', { active: filterType === 'running' }]" @click="setFilter('running')">
                    <text class="count-num running">{{ runningCount }}</text>
                    <text class="count-label">正在运行</text>
                </view>
                <view :class="['device-count', { active: filterType === 'stopped' }]" @click="setFilter('stopped')">
                    <text class="count-num stopped">{{ stoppedCount }}</text>
                    <text class="count-label">停止运行</text>
                </view>
                <view :class="['device-count', { active: filterType === 'all' }]" @click="setFilter('all')">
                    <text class="count-num">{{ totalCount }}</text>
                    <text class="count-label">全部设备</text>
                </view>
            </view>
        </view>

        <view class="content">
            <view class="search-bar">
                <view class="search-input-wrap">
                    <text class="search-icon">🔍</text>
                    <input class="search-input" placeholder="搜索设备名称" v-model="searchText" />
                </view>
            </view>

            <view class="device-list">
                <view 
                    v-for="device in filteredDevices" 
                    :key="device.deviceKey"
                    class="device-card"
                    @click="goToDeviceDetail(device)"
                >
                    <view class="device-header">
                        <view :class="['status-indicator', device.statusText === '在线' ? 'online' : 'offline']"></view>
                        <text class="device-name">{{ device.deviceName }}</text>
                        <text :class="['status-badge', device.statusText === '在线' ? 'online' : 'offline']">{{ device.statusText }}</text>
                    </view>
                    <view class="device-info">
                        <view class="info-row">
                            <text class="info-label">任务:</text>
                            <text class="info-value">{{ device.currentTask || '空闲' }}</text>
                        </view>
                        <view class="info-row">
                            <text class="info-label">游戏大区:</text>
                            <text class="info-value">{{ device.gameRegion || '-' }}</text>
                        </view>
                        <view class="info-row">
                            <text class="info-label">轻享服:</text>
                            <text :class="['info-value', device.isLuxuryClothing ? 'yes' : 'no']">
                                {{ device.isLuxuryClothing ? '是' : '否' }}
                            </text>
                        </view>
                        <view class="info-row">
                            <text class="info-label">状态:</text>
                            <text :class="['info-value', 'status-text', device.status === 2 ? 'running' : device.status === 1 ? 'paused' : 'closed']">
                                {{ getStatusText(device.status) }}
                            </text>
                        </view>
                    </view>
                    <view class="device-footer">
                        <text class="last-online">最后更新: {{ device.lastOnline }}</text>
                    </view>
                </view>

                <view v-if="filteredDevices.length === 0" class="empty-state">
                    <text class="empty-icon">📱</text>
                    <text class="empty-text">暂无设备</text>
                </view>
            </view>
        </view>

        <view class="bottom-nav">
            <view class="nav-item active">
                <text class="nav-icon">📱</text>
                <text class="nav-text">设备</text>
            </view>
            <view class="nav-item" @click="refreshDevices">
                <text class="nav-icon">🔄</text>
                <text class="nav-text">刷新</text>
            </view>
        </view>
    </view>
</template>

<script>
    import api from '../../utils/api.js';

    export default {
        data() {
            return {
                devices: [],
                searchText: '',
                isOnline: false,
                filterType: 'all'
            };
        },
        computed: {
            filteredDevices() {
                let result = this.devices;
                
                if (this.filterType === 'online') {
                    result = result.filter(d => d.statusText === '在线');
                } else if (this.filterType === 'offline') {
                    result = result.filter(d => d.statusText === '离线');
                } else if (this.filterType === 'running') {
                    result = result.filter(d => d.status === 2);
                } else if (this.filterType === 'stopped') {
                    result = result.filter(d => d.status === 1 || d.status === 3);
                }
                
                if (this.searchText) {
                    result = result.filter(d => 
                        d.deviceName?.toLowerCase().includes(this.searchText.toLowerCase())
                    );
                }
                
                return result;
            },
            onlineCount() {
                return this.devices.filter(d => d.statusText === '在线').length;
            },
            offlineCount() {
                return this.devices.filter(d => d.statusText === '离线').length;
            },
            totalCount() {
                return this.devices.length;
            },
            runningCount() {
                return this.devices.filter(d => d.status === 2).length;
            },
            stoppedCount() {
                return this.devices.filter(d => d.status === 1 || d.status === 3).length;
            }
        },
        onLoad() {
            this.checkLogin();
        },
        onShow() {
            this.refreshDevices();
        },
        methods: {
            checkLogin() {
                const userId = uni.getStorageSync('userId');
                if (!userId) {
                    uni.redirectTo({
                        url: '/pages/login/index'
                    });
                    return;
                }
                this.loadDevices();
            },
            async loadDevices() {
                const userId = uni.getStorageSync('userId');
                if (!userId) {
                    uni.redirectTo({
                        url: '/pages/login/index'
                    });
                    return;
                }

                uni.showLoading({ title: '加载设备...' });
                try {
                    // 保存现有的截图信息
                    const existingScreenshots = {};
                    if (this.devices) {
                        this.devices.forEach(device => {
                            if (device.client?.id && device.screenshot) {
                                existingScreenshots[device.client.id] = device.screenshot;
                            }
                        });
                    }

                    // 通过 API 获取客户端数据（传入userId）
                    const clients = await api.getClients(userId);
                    const clientStatuses = await api.getClientStatuses(userId);
                    const taskStatuses = await api.getTaskStatuses(userId);

                    // 将客户端数据转换为 DeviceInfo
                    const deviceInfos = [];
                    for (const client of clients) {
                        const clientId = client.Id || client.id;
                        const deviceInfo = {
                            client: client,
                            deviceKey: client.ClientId || client.clientId,
                            statusText: (client.IsActive || client.isActive) ? '在线' : '离线',
                            statusColor: (client.IsActive || client.isActive) ? 'green' : 'red',
                            deviceName: client.ClientName || client.clientName,
                            ipAddress: '未知',
                            lastOnline: (client.UpdatedAt || client.updatedAt) ? this.formatTime(client.UpdatedAt || client.updatedAt) : '-',
                            taskStatusList: []
                        };

                        // 恢复截图信息
                        if (existingScreenshots[clientId]) {
                            deviceInfo.screenshot = existingScreenshots[clientId];
                        }

                        // 查找对应的客户端状态
                        const clientStatus = clientStatuses.find(cs => cs.ClientId === clientId || cs.clientId === clientId);
                        if (clientStatus) {
                            deviceInfo.clientStatus = clientStatus;
                            deviceInfo.gameRegion = clientStatus.GameRegion || clientStatus.gameRegion;
                            deviceInfo.isLuxuryClothing = clientStatus.IsLuxuryClothing || clientStatus.isLuxuryClothing;
                            deviceInfo.currentTask = clientStatus.CurrentTask || clientStatus.currentTask;
                            deviceInfo.status = clientStatus.Status || clientStatus.status;
                            deviceInfo.lastOnline = (clientStatus.UploadedAt || clientStatus.uploadedAt) ? this.formatTime(clientStatus.UploadedAt || clientStatus.uploadedAt) : '-';
                            if (clientStatus.Screenshot || clientStatus.screenshot) {
                                deviceInfo.screenshot = clientStatus.Screenshot || clientStatus.screenshot;
                            }

                            // 获取该客户端的任务状态
                            const clientTaskStatuses = taskStatuses.filter(ts => ts.ClientId === clientId || ts.clientId === clientId);
                            deviceInfo.taskStatusList = clientTaskStatuses;
                        }

                        // 根据客户端激活状态设置状态值（参考WPF逻辑）
                        if (!client.IsActive && !client.isActive) {
                            if (clientStatus) {
                                deviceInfo.status = 3;
                            }
                        }

                        if ((client.IsActive || client.isActive) && clientStatus) {
                            const timeDiff = new Date() - new Date(clientStatus.UploadedAt || clientStatus.uploadedAt);
                            if (timeDiff > 10 * 60 * 1000) { // 10分钟
                                deviceInfo.statusText = '离线';
                            }
                        }

                        if (deviceInfo.status === 2 && deviceInfo.statusText === '离线') {
                            deviceInfo.statusText = '在线';
                        }

                        deviceInfos.push(deviceInfo);
                    }

                    // 优先按在线状态排序（在线在前），再按设备名称排序
                    this.devices = deviceInfos.sort((a, b) => {
                        const statusOrder = (status) => status === '在线' ? 0 : 1;
                        const aStatus = statusOrder(a.statusText);
                        const bStatus = statusOrder(b.statusText);
                        
                        if (aStatus !== bStatus) {
                            return aStatus - bStatus;
                        }
                        
                        return a.deviceName.localeCompare(b.deviceName);
                    });
                    this.isOnline = this.devices.length > 0;
                } catch (err) {
                    // console.error('加载设备失败:', err);
                    uni.showToast({
                        title: '加载失败',
                        icon: 'none',
                        duration: 2000
                    });
                } finally {
                    uni.hideLoading();
                }
            },

            refreshDevices() {
                this.loadDevices();
            },

            setFilter(type) {
                this.filterType = type;
            },

            goToDeviceDetail(device) {
                uni.navigateTo({
                    url: `/pages/device/detail?deviceKey=${device.deviceKey}`
                });
            },

            formatTime(dateStr) {
                try {
                    const date = new Date(dateStr);
                    return date.toLocaleTimeString('zh-CN', { hour: '2-digit', minute: '2-digit', second: '2-digit' });
                } catch {
                    return '-';
                }
            },

            getStatusText(status) {
                switch (status) {
                    case 1: return '暂停';
                    case 2: return '运行';
                    case 3: return '关闭';
                    default: return '未知';
                }
            }
        }
    };
</script>

<style lang="scss">
    .container {
        min-height: 100vh;
        background: linear-gradient(180deg, #1a1a2e 0%, #16213e 100%);
        padding-bottom: 160rpx;
    }

    .header {
        padding: 80rpx 30rpx 30rpx;
        background: linear-gradient(135deg, #16213e 0%, #0f3460 100%);
        border-radius: 0 0 40rpx 40rpx;
    }

    .header-top {
        display: flex;
        justify-content: space-between;
        align-items: center;
        margin-bottom: 30rpx;
    }

    .title {
        font-size: 40rpx;
        font-weight: bold;
        color: #fff;
    }

    .status-bar {
        display: flex;
        align-items: center;
        gap: 10rpx;
    }

    .status-dot {
        width: 16rpx;
        height: 16rpx;
        border-radius: 50%;
        background: #ff0000;

        &.connected {
            background: #00ff00;
            animation: pulse 2s infinite;
        }
    }

    @keyframes pulse {
        0%, 100% { opacity: 1; }
        50% { opacity: 0.5; }
    }

    .status-text {
        font-size: 24rpx;
        color: #888;
    }

    .header-bottom {
        display: flex;
        justify-content: space-around;
        background: rgba(255, 255, 255, 0.1);
        border-radius: 20rpx;
        padding: 20rpx;
    }

    .device-count {
        display: flex;
        flex-direction: column;
        align-items: center;
        padding: 10rpx;
        border-radius: 15rpx;
        transition: all 0.3s;

        &.active {
            background: rgba(74, 144, 217, 0.3);
        }
    }

    .count-num {
        font-size: 48rpx;
        font-weight: bold;
        color: #4a90d9;

        &.running {
            color: #44ff44;
        }

        &.stopped {
            color: #ff4444;
        }
    }

    .count-label {
        font-size: 24rpx;
        color: #888;
        margin-top: 5rpx;
    }

    .content {
        padding: 20rpx;
    }

    .search-bar {
        margin-bottom: 20rpx;
    }

    .search-input-wrap {
        display: flex;
        align-items: center;
        background: rgba(255, 255, 255, 0.1);
        border-radius: 30rpx;
        padding: 15rpx 25rpx;
    }

    .search-icon {
        font-size: 28rpx;
        margin-right: 15rpx;
    }

    .search-input {
        flex: 1;
        background: transparent;
        border: none;
        color: #fff;
        font-size: 28rpx;
    }

    .device-list {
        display: flex;
        flex-direction: column;
        gap: 20rpx;
    }

    .device-card {
        background: rgba(255, 255, 255, 0.05);
        border-radius: 20rpx;
        padding: 25rpx;
        border: 2rpx solid transparent;
        transition: all 0.3s;

        &:active {
            border-color: #4a90d9;
            background: rgba(74, 144, 217, 0.1);
        }
    }

    .device-header {
        display: flex;
        align-items: center;
        gap: 15rpx;
        margin-bottom: 20rpx;
    }

    .status-indicator {
        width: 16rpx;
        height: 16rpx;
        border-radius: 50%;
        background: #ff0000;

        &.online {
            background: #00ff00;
        }
    }

    .device-name {
        flex: 1;
        font-size: 32rpx;
        font-weight: bold;
        color: #fff;
    }

    .status-badge {
        font-size: 22rpx;
        padding: 5rpx 15rpx;
        border-radius: 20rpx;
        background: rgba(255, 0, 0, 0.2);
        color: #ff4444;

        &.online {
            background: rgba(0, 255, 0, 0.2);
            color: #44ff44;
        }

        &.offline {
            background: rgba(255, 0, 0, 0.2);
            color: #ff4444;
        }
    }

    .device-info {
        display: flex;
        flex-wrap: wrap;
        gap: 20rpx;
        margin-bottom: 15rpx;
    }

    .info-row {
        display: flex;
        gap: 10rpx;
    }

    .info-label {
        font-size: 26rpx;
        color: #888;
    }

    .info-value {
        font-size: 26rpx;
        color: #fff;
        min-width: 150rpx;
        max-width: 60%;
        text-align: right;
        word-break: break-all;

        &.gold {
            color: #ffd700;
        }

        &.silver {
            color: #c0c0c0;
        }
    }

    .status-text {
        font-weight: bold;

        &.running {
            color: #44ff44;
        }

        &.paused {
            color: #ffaa00;
        }

        &.closed {
            color: #ff4444;
        }
    }

    .info-value {
        &.yes {
            color: #44ff44;
        }

        &.no {
            color: #888;
        }
    }

    .device-footer {
        padding-top: 15rpx;
        border-top: 1rpx solid rgba(255, 255, 255, 0.1);
    }

    .last-online {
        font-size: 22rpx;
        color: #666;
    }

    .empty-state {
        display: flex;
        flex-direction: column;
        align-items: center;
        padding: 100rpx 0;
    }

    .empty-icon {
        font-size: 80rpx;
        margin-bottom: 20rpx;
    }

    .empty-text {
        font-size: 28rpx;
        color: #666;
    }

    .bottom-nav {
        position: fixed;
        bottom: 0;
        left: 0;
        right: 0;
        display: flex;
        background: #1a1a2e;
        padding: 20rpx 0;
        padding-bottom: calc(20rpx + env(safe-area-inset-bottom));
        border-top: 1rpx solid rgba(255, 255, 255, 0.1);
    }

    .nav-item {
        flex: 1;
        display: flex;
        flex-direction: column;
        align-items: center;
        gap: 5rpx;
        position: relative;

        &.active {
            .nav-text {
                color: #4a90d9;
            }
        }
    }

    .nav-icon {
        font-size: 36rpx;
    }

    .nav-text {
        font-size: 22rpx;
        color: #888;
    }

    .badge {
        position: absolute;
        top: -5rpx;
        right: 20rpx;
        min-width: 32rpx;
        height: 32rpx;
        background: #ff4444;
        border-radius: 16rpx;
        font-size: 20rpx;
        color: #fff;
        display: flex;
        align-items: center;
        justify-content: center;
        padding: 0 8rpx;
    }
</style>
